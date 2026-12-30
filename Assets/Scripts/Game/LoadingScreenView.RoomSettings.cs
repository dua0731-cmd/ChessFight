using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The room's settings, down the right of its screen (LoadingScreenView.Room.cs).
    // R703: the round's flow rules; R1117 (the user 2026-12-18: "방생성에서 현재 있는 모든 코스 맵이랑 미니게임을 선택 할 수 있게"):
    // the course, slot by slot; R1124 (2026-12-20): the bots' personalities. All three were pages of a window opened by
    // "방 설정". R1147: always in view, one tab each, so everyone in the room sees what will be played; a rule says what it
    // does under its name, and a slot of the course is one row with its map's name and picture, turned with two arrows.
    // Only the manager's clicks count.
    // R1185: the course stands beside the chat too, a small plate a slot with what was picked for it, whichever page is open; a press on one
    // opens the 코스 page.
    // R1214 (dy 2026-12-28): the first page is the room's mode and its size, changed here without making another room. A Sword
    // Fight room has that page and the bots'.
    public sealed partial class LoadingScreenView
    {
        // The manager picked a flow rule: the room's rules with that choice (PawnRushRules.Encode).
        public event Action<int> RulesRequested;
        // The manager picked a section for a slot: the room's course picks with that one (PawnRushCoursePicks).
        public event Action<int> CourseRequested;

        // R1214: the manager picked another mode for the room (its key), or another size a side.
        public event Action<string> RoomModeRequested;
        public event Action<int> RoomSizeRequested;

        const int MatchTab = 0, RulesTab = 1, CourseTab = 2, BotsTab = 3;

        sealed class CourseRow
        {
            public int Slot, Count;
            public bool Alone;      // a round always plays the one section here (the ending)
            public bool Settled;    // so it does in this room: 폰 러쉬 추가판 draws among the new throne rooms (R1257)
            public VisualElement Root;
            public LeanPicture Picture;
            public Label Name, Draft, Plan;
            public Button Less, More;
            public int At = -1;
            // the width the name was last fitted into
            public float Room;
            public bool Pictured;
        }

        // A course row's inside, its picture and its two arrows (NetworkHud.uss .rm-slot).
        const float SlotWide = 301f, SlotPicture = 86f, SlotSteps = 74f;

        VisualElement settingsBox, settingsTabs, matchPage, rulesPage, coursePage, botsPage, planBox;
        readonly Button[] settingsTab = new Button[4];
        int settingsAt = MatchTab;
        readonly List<KeyValuePair<string, Button>> modePicks = new List<KeyValuePair<string, Button>>();
        readonly Button[] sizePicks = new Button[MatchFormat.Largest + 1];
        // Per flow rule (PawnRushRules' order), its choices' buttons.
        readonly List<Button[]> ruleButtons = new List<Button[]>();
        readonly Button[] finishPicks = new Button[PawnRushRules.FinishChoices.Length];
        readonly Button[] padPicks = new Button[PawnRushRules.PadsChoices.Length];   // R1257: shown in a room of 폰 러쉬 추가판
        VisualElement padBox;
        readonly List<CourseRow> courseRows = new List<CourseRow>();

        // The slots' short names (PawnRushSections.SlotNames are the editor's).
        static readonly string[] CourseSlotNames = { "초반", "미니게임 1", "중반", "미니게임 2", "후반", "엔딩" };

        void BuildRoomSettings()
        {
            settingsBox = Box("rm-panel");
            settingsBox.pickingMode = PickingMode.Position;
            var head = Box("rm-panel-head");
            var title = Text(Loc.T("방 설정"), "rm-panel-title");
            head.Add(title);
            head.Add(Box("grow"));
            head.Add(Text(Loc.T("방장만 바꿀 수 있습니다"), "rm-panel-note"));
            settingsBox.Add(head);

            settingsTabs = Box("rm-tabs");
            string[] names = { Loc.T("모드와 인원"), Loc.T("규칙"), Loc.T("코스"), Loc.T("봇 성격") };
            for (int i = 0; i < names.Length; i++)
            {
                int at = i;
                settingsTab[i] = Press(names[i], "rm-tab " + MenuSound.SoundClass(MenuSound.Kind.Tab), () => settingsAt = at);
                settingsTabs.Add(settingsTab[i]);
            }
            settingsBox.Add(settingsTabs);
            BuildMatch();
            BuildRules();
            BuildCourse();
            BuildBots();
            roomStage.Add(settingsBox);
            BuildPlan();
        }

        // R1185: this match's course, beside the chat.
        void BuildPlan()
        {
            planBox = Box("rm-plan");
            planBox.Add(Text(Loc.T("이번 판 코스"), "rm-plan-title"));
            var list = Box("rm-plan-list");
            foreach (var row in courseRows)
            {
                var plate = Press("", "rm-plan-slot " + MenuSound.SoundClass(MenuSound.Kind.Tab), () => settingsAt = CourseTab);
                plate.Add(Text(Loc.T(SlotWords(row.Slot)), "rm-plan-kind"));
                row.Plan = Text("", "rm-plan-name");
                plate.Add(row.Plan);
                list.Add(plate);
            }
            planBox.Add(list);
            roomStage.Add(planBox);
        }

        static string SlotWords(int slot) => slot < CourseSlotNames.Length ? CourseSlotNames[slot] : PawnRushSections.SlotNames[slot];

        void BuildMatch()
        {
            matchPage = Box("rm-page");
            matchPage.Add(Text(Loc.T("게임 모드"), "rm-label"));
            var list = Box("rm-picks");
            string toggle = " " + MenuSound.SoundClass(MenuSound.Kind.Toggle);
            foreach (var mode in GameModes.RoomModes)
            {
                if (GameModes.Find(mode.Key) == null) continue;   // (추가판 in a released build, R1197)
                string key = mode.Key;
                var button = Press("", "rm-pick" + toggle, () => { if (State.CanSetMode && State.ModeKey != key) RoomModeRequested?.Invoke(key); });
                button.Add(Text(Loc.T(mode.Name), "rm-pick-name"));
                button.Add(Text(Loc.T(mode.Tagline), "rm-pick-text"));
                modePicks.Add(new KeyValuePair<string, Button>(key, button));
                list.Add(button);
            }
            matchPage.Add(list);
            matchPage.Add(Text(Loc.T("팀 인원"), "rm-label"));
            VisualElement line = null;
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                if ((n - MatchFormat.Smallest) % 2 == 0) { line = Box("rm-picks-row"); matchPage.Add(line); }
                int size = n;
                sizePicks[n] = Press(Loc.F("{0} 대 {1}", n, n), "rm-chip" + toggle, () => { if (State.CanSetSize[size]) RoomSizeRequested?.Invoke(size); });
                line.Add(sizePicks[n]);
            }
            matchPage.Add(Text(Loc.T("인원을 줄이면 봇이 먼저 빠집니다. 남는 사람은 상대 팀 빈자리나 관전석으로 옮겨집니다."), "rm-hint"));
            settingsBox.Add(matchPage);
        }

        void SyncMatch()
        {
            foreach (var pick in modePicks) Picked(pick.Value, pick.Key == State.ModeKey, State.CanSetMode);
            for (int n = MatchFormat.Smallest; n <= MatchFormat.Largest; n++)
            {
                bool now = n == State.Expected / 2;
                Picked(sizePicks[n], now, State.CanSetSize[n]);
                // the manager sees which sizes the room's people do not fit in
                sizePicks[n].EnableInClassList("rm-cannot", State.CanSetMode && !now && !State.CanSetSize[n]);
            }
        }

        void BuildRules()
        {
            rulesPage = Box("rm-page");
            rulesPage.AddToClassList("rm-rules");
            int shown = 0;
            for (int s = 0; s < PawnRushRules.PanelSettings; s++) if (PawnRushRules.ChoiceNames(s).Length > 1) shown++;
            // (12-05 fun test: PanelSettings adds the promotion rows while the fun test is on; four rules only fit as rows
            // of names.)
            bool tight = shown > 2;
            for (int setting = 0; setting < PawnRushRules.PanelSettings; setting++)
            {
                var names = PawnRushRules.ChoiceNames(setting);
                var buttons = new Button[names.Length];
                ruleButtons.Add(buttons);
                // R1042: a setting with one choice (the ending map: hall E only; R1234: the relief and the pad too) is not shown.
                if (names.Length < 2) continue;
                rulesPage.Add(Text(Loc.T(PawnRushRules.SettingName(setting)), "rm-label"));
                var list = Box(tight ? "rm-picks-row" : "rm-picks");
                for (int k = 0; k < names.Length; k++)
                {
                    int s = setting, c = k;
                    var button = Press(tight ? Loc.T(names[c]) : "", (tight ? "rm-chip" : "rm-pick") + " " + MenuSound.SoundClass(MenuSound.Kind.Toggle), () =>
                    {
                        if (State.CanSetRules && PawnRushRules.Ready(s, c)) RulesRequested?.Invoke(PawnRushRules.Decode(State.Rules).With(s, c).Encode());
                    });
                    if (!tight) button.Add(Text(Loc.T(names[c]), "rm-pick-name"));
                    buttons[c] = button;
                    list.Add(button);
                }
                rulesPage.Add(list);
            }
            // R1214: when a race with bots ends (PawnRushRules.Finish), a row of names under the others.
            rulesPage.Add(Text(Loc.T(PawnRushRules.FinishName), "rm-label"));
            var ends = Box("rm-picks-row");
            for (int k = 0; k < finishPicks.Length; k++)
            {
                int c = k;
                finishPicks[k] = Press(Loc.T(PawnRushRules.FinishChoices[k]), "rm-chip " + MenuSound.SoundClass(MenuSound.Kind.Toggle), () =>
                {
                    if (State.CanSetRules) RulesRequested?.Invoke(PawnRushRules.Decode(State.Rules).With(PawnRushRules.FinishSetting, c).Encode());
                });
                ends.Add(finishPicks[k]);
            }
            rulesPage.Add(ends);
            // R1257 (dy 2026-12-30): how many promotion pads a team has in a mini-game section, 폰 러쉬 추가판 only (SyncRules).
            padBox = Box("rm-rules");
            padBox.Add(Text(Loc.T(PawnRushRules.PadsName), "rm-label"));
            var pads = Box("rm-picks-row");
            for (int k = 0; k < padPicks.Length; k++)
            {
                int c = k;
                padPicks[k] = Press(Loc.T(PawnRushRules.PadsChoices[k]), "rm-chip " + MenuSound.SoundClass(MenuSound.Kind.Toggle), () =>
                {
                    if (State.CanSetRules) RulesRequested?.Invoke(PawnRushRules.Decode(State.Rules).With(PawnRushRules.PadsSetting, c).Encode());
                });
                pads.Add(padPicks[k]);
            }
            padBox.Add(pads);
            rulesPage.Add(padBox);
            settingsBox.Add(rulesPage);
        }

        // A row a slot (PawnRushSections' order): 무작위 (drawn from the seed) and every section on the slot's list in the
        // course table (Resources/Loading/PawnRushCourse.txt) - the slot's own, then its drafts, tagged 제작 중. A slot with
        // one section only says which. The ending has nothing to draw either: its first choice is the game's own hall, then come
        // the throne rooms made to be compared by playing (R1215). The round and the entrance screen pin the picks alike
        // (PawnRushRound, PawnRushCourseTable.Picks).
        void BuildCourse()
        {
            coursePage = Box("rm-page");
            coursePage.AddToClassList("rm-course");
            var table = PawnRushCourseNames.Table;
            for (int slot = 0; slot < PawnRushSections.SlotCount; slot++)
            {
                var row = new CourseRow { Slot = slot, Count = Math.Min(table.Names(slot).Count, PawnRushCoursePicks.MaxChoice), Alone = table.Drawn(slot) == 1 };
                row.Root = Box("rm-slot wn");
                row.Picture = new LeanPicture();
                row.Picture.AddToClassList("rm-slot-picture");
                row.Root.Add(row.Picture);
                var words = Box("rm-slot-words");
                var line = Box("rm-slot-line");
                line.Add(Text(Loc.T(SlotWords(slot)), "rm-slot-kind"));
                row.Draft = Text(Loc.T("제작 중"), "rm-slot-draft wn");
                line.Add(row.Draft);
                words.Add(line);
                row.Name = Text("", "rm-slot-name");
                words.Add(row.Name);
                row.Root.Add(words);
                if (row.Count > 1)
                {
                    row.Less = Stepper(MenuMarks.Icon.Prev, () => TurnCourse(row, -1));
                    row.More = Stepper(MenuMarks.Icon.Next, () => TurnCourse(row, 1));
                    row.Root.Add(row.Less);
                    row.Root.Add(row.More);
                }
                courseRows.Add(row);
                coursePage.Add(row.Root);
            }
            settingsBox.Add(coursePage);
        }

        static Button Stepper(MenuMarks.Icon icon, Action clicked, string look = "rm-step", string markLook = "rm-step-mark")
        {
            var button = Press("", look, clicked);
            var mark = new MenuMarks.IconMark(icon, 3f);
            mark.AddToClassList(markLook);
            button.Add(mark);
            return button;
        }

        void TurnCourse(CourseRow row, int by)
        {
            if (!State.CanSetRules) return;
            int to = Mod(CourseAt(row) + by, row.Count + 1);
            if (row.Settled && to == 1) to = Mod(to + by, row.Count + 1);   // the first choice's own section again
            CourseRequested?.Invoke(PawnRushCoursePicks.With(State.Course, row.Slot, to));
        }

        // The slot's pick: 0 무작위, n the n-th on its list. One past the list (an older table) plays the draw.
        int CourseAt(CourseRow row)
        {
            int at = PawnRushCoursePicks.Get(State.Course, row.Slot);
            return at > row.Count || row.Settled && at == 1 ? PawnRushCoursePicks.Random : at;
        }

        // A section's name as these screens show it: the graybox's mark is the editor's.
        static string SectionWords(string name) => PawnRushSections.Words(Loc.T((name ?? "").Replace(" (회색 상자)", "").Replace(" (임시)", "")));

        void SyncRoomSettings()
        {
            bool rush = State.PawnRushRoom, bots = rush || State.SwordRoom;
            Shown(settingsBox, bots);
            if (!bots) { Shown(planBox, false); return; }
            int at = rush || settingsAt == BotsTab ? settingsAt : MatchTab;
            for (int i = 0; i < settingsTab.Length; i++) settingsTab[i].EnableInClassList("rm-tab-on", i == at);
            Shown(settingsTab[RulesTab], rush);
            Shown(settingsTab[CourseTab], rush);
            Shown(matchPage, at == MatchTab);
            Shown(rulesPage, at == RulesTab);
            Shown(coursePage, at == CourseTab);
            Shown(botsPage, at == BotsTab);
            if (at == MatchTab) SyncMatch();
            else if (at == RulesTab) SyncRules();
            else if (at == BotsTab) SyncBots();
            if (rush) SyncCourse();
            Shown(planBox, rush);
        }

        void SyncRules()
        {
            var rules = PawnRushRules.Decode(State.Rules);
            for (int setting = 0; setting < ruleButtons.Count; setting++)
                for (int choice = 0; choice < ruleButtons[setting].Length; choice++)
                    Picked(ruleButtons[setting][choice], rules.Of(setting) == choice, State.CanSetRules && PawnRushRules.Ready(setting, choice));
            for (int choice = 0; choice < finishPicks.Length; choice++) Picked(finishPicks[choice], rules.Finish == choice, State.CanSetRules);
            Shown(padBox, GameModes.PawnRushPlusMode(State.ModeKey));
            for (int choice = 0; choice < padPicks.Length; choice++) Picked(padPicks[choice], rules.Pads == choice, State.CanSetRules);
        }

        // A choice: lit when it is the room's, and pressable for the manager.
        static void Picked(Button button, bool on, bool can)
        {
            if (button == null) return;
            button.EnableInClassList("rm-on", on);
            button.SetEnabled(can);
        }

        void SyncCourse()
        {
            var table = PawnRushCourseNames.Table;
            foreach (var row in courseRows)
            {
                Shown(row.Less, State.CanSetRules);
                Shown(row.More, State.CanSetRules);
                bool settled = row.Alone && !(row.Slot == PawnRushPlus.EndingSlot && GameModes.PawnRushPlusMode(State.ModeKey));
                bool turned = row.Settled != settled;
                row.Settled = settled;
                int at = CourseAt(row);
                turned |= row.At != at;
                if (turned) SyncSlot(row, at, table);
                float room = SlotWide - (row.Pictured ? SlotPicture : 0f) - (State.CanSetRules ? SlotSteps : 0f);
                if ((turned || row.Room != room) && row.Name.resolvedStyle.fontSize > 0f)
                {
                    row.Room = room;
                    Fit(row.Name, row.Name.text, 15f, room, 12f, true);
                }
            }
        }

        void SyncSlot(CourseRow row, int at, PawnRushCourseTable table)
        {
            row.At = at;
            row.Room = 0f;
            var names = table.Names(row.Slot);
            bool only = row.Count < 2, pinned = !only && at > 0;
            Say(row.Name, pinned ? SectionWords(names[at - 1])
                        : !only && !row.Settled ? Loc.T("무작위")
                        : row.Slot == PawnRushSections.SlotCount - 1 ? Loc.T("국왕 알현실") : names.Count > 0 ? SectionWords(names[0]) : "");
            // The plan's small plate says 엔딩 already: the throne room's own words have it to themselves.
            string name = row.Name.text, hall = Loc.T("국왕 알현실") + " ";
            Say(row.Plan, name.StartsWith(hall, StringComparison.Ordinal) ? name.Substring(hall.Length) : name);
            Shown(row.Draft, pinned && at - 1 >= table.Drawn(row.Slot));
            row.Root.EnableInClassList("rm-slot-on", pinned);
            var keys = table.Keys(row.Slot);
            var picture = pinned && PawnRushSections.Kind[row.Slot] == PawnRushSections.KindMiniGame && at - 1 < keys.Count ? Art(keys[at - 1]) : null;
            row.Pictured = picture != null;
            Shown(row.Picture, row.Pictured);
            row.Root.EnableInClassList("rm-slot-pictured", row.Pictured);
            row.Picture.Picture = picture;
        }
    }
}

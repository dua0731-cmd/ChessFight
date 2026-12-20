using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어"): the room's settings
    // window gets two tabs, "규칙 · 코스" (the flow rules and the course, as before) and "봇 성격": the room's bots as
    // buttons ("모든 봇" first, then each bot by side and number with its pick), and under them the play types and the
    // levels for the one picked - "무작위" first (drawn as every match does). Pawn Rush rooms offer its seven types, Sword
    // Fight rooms theirs (BotSeatPicks). Only the manager's clicks count (BotPickRequested: the seat or AllSeats, a level
    // or a type, the value); the room keeps the picks ("botpicks") and the physics host's bots play them.
    public sealed partial class LoadingScreenView
    {
        public event Action<int, bool, int> BotPickRequested;
        // R1128 (the user 2026-12-21: "봇 AI를 켜고 끌 수 있게"; asked, they chose this page, on by default, off = the bots stand
        // still): the room's bots' AI, the manager's click only (true on). The room keeps it ("botai", BotSeatPicks.AiKey).
        public event Action<bool> BotAiRequested;
        readonly Button[] aiChips = new Button[2];   // [0] 켜짐, [1] 꺼짐

        VisualElement rulesPage, botsPage, rulesTabs;
        Button rulesTab, botsTab;
        bool botsTabOn;
        // The bot buttons: [0] 모든 봇, [1 + seat] that seat's bot (shown when a bot sits there).
        readonly Button[] botChips = new Button[BotSeatPicks.Seats + 1];
        readonly Button[] typeChips = new Button[BotSeatPicks.TypeCount + 1];
        readonly Button[] levelChips = new Button[BotSeatPicks.LevelCount + 1];
        Label botsNote, botsEmpty;
        int botPicked = BotSeatPicks.AllSeats;
        bool typesSword;

        // The tabs in the window's head, after the title (no line of their own: the Pawn Rush window is tall already), and
        // the page the rules and the course go on (BuildRules).
        void BuildRuleTabs(VisualElement head)
        {
            rulesTabs = Box("load-rules-tabs");
            rulesTab = Small(Loc.T("규칙 · 코스"), "load-rule-btn");
            rulesTab.AddToClassList("load-rules-tab");
            rulesTab.style.display = DisplayStyle.Flex;
            rulesTab.clicked += () => botsTabOn = false;
            botsTab = Small(Loc.T("봇 성격"), "load-rule-btn");
            botsTab.AddToClassList("load-rules-tab");
            botsTab.style.display = DisplayStyle.Flex;
            botsTab.clicked += () => botsTabOn = true;
            rulesTabs.Add(rulesTab);
            rulesTabs.Add(botsTab);
            head.Insert(Math.Min(1, head.childCount), rulesTabs);
            rulesPage = Box("load-rules-page");
            rulesBox.Add(rulesPage);
        }

        void BuildBots()
        {
            botsPage = Box("load-bots");
            var head = Box("load-course-head");
            head.Add(Text(Loc.T("봇"), "load-rules-label"));
            var gap = new VisualElement { pickingMode = PickingMode.Ignore };
            gap.AddToClassList("grow");
            head.Add(gap);
            botsNote = Text("", "load-rules-note");
            head.Add(botsNote);
            botsPage.Add(head);

            // R1128: 봇 AI [켜짐][꺼짐], what off does after them.
            var ai = Box("load-bots-ai");
            ai.Add(Text(Loc.T("봇 AI"), "load-rules-label"));
            for (int c = 0; c < 2; c++)
            {
                bool on = c == 0;
                var chip = Small(on ? Loc.T("켜짐") : Loc.T("꺼짐"), "load-rule-btn");
                chip.AddToClassList("load-bot-ai-btn");
                chip.style.display = DisplayStyle.Flex;
                chip.clicked += () => { if (State.CanSetRules) BotAiRequested?.Invoke(on); };
                aiChips[c] = chip;
                ai.Add(chip);
            }
            ai.Add(Text(Loc.T("끄면 봇이 제자리에 서 있습니다 · 게임이 느릴 때 쓰세요"), "load-bots-hint"));
            botsPage.Add(ai);

            var chips = Box("load-bots-row");
            for (int i = 0; i <= BotSeatPicks.Seats; i++)
            {
                int seat = i == 0 ? BotSeatPicks.AllSeats : i - 1;
                var chip = Small(i == 0 ? Loc.T("모든 봇") : "", "load-rule-btn");
                chip.AddToClassList("load-bot-chip");
                chip.clicked += () => botPicked = seat;
                botChips[i] = chip;
                chips.Add(chip);
            }
            botsPage.Add(chips);
            botsEmpty = Text(Loc.T("봇이 없습니다 · 팀 이름 옆의 봇 +로 넣을 수 있습니다"), "load-bots-hint");
            botsPage.Add(botsEmpty);

            botsPage.Add(Text(Loc.T("성격"), "load-rules-label"));
            var types = Box("load-course-row");
            for (int c = 0; c <= BotSeatPicks.TypeCount; c++)
            {
                int choice = c;
                var chip = Small(Loc.T("무작위"), "load-rule-btn");
                chip.AddToClassList("load-course-btn");
                chip.style.display = DisplayStyle.Flex;
                chip.clicked += () => { if (State.CanSetRules) BotPickRequested?.Invoke(botPicked, false, choice); };
                typeChips[c] = chip;
                types.Add(chip);
            }
            botsPage.Add(types);

            botsPage.Add(Text(Loc.T("수준"), "load-rules-label"));
            var levels = Box("load-rules-row");
            for (int c = 0; c <= BotSeatPicks.LevelCount; c++)
            {
                int choice = c;
                var chip = Small(c == 0 ? Loc.T("무작위") : Loc.T(BotSeatPicks.LevelNames[c - 1]), "load-rule-btn");
                chip.style.display = DisplayStyle.Flex;
                if (c == BotSeatPicks.LevelCount) chip.style.marginRight = 0;
                chip.clicked += () => { if (State.CanSetRules) BotPickRequested?.Invoke(botPicked, true, choice); };
                levelChips[c] = chip;
                levels.Add(chip);
            }
            botsPage.Add(levels);
            botsPage.Add(Text(Loc.T("무작위는 평소처럼 섞입니다 · 사람이 앉은 자리에는 쓰지 않습니다"), "load-bots-hint"));
            rulesBox.Add(botsPage);
            SetTypeWords(false);
        }

        // The type buttons' words for the room's mode.
        void SetTypeWords(bool sword)
        {
            typesSword = sword;
            var names = sword ? BotSeatPicks.SwordNames : BotSeatPicks.RushNames;
            for (int c = 1; c <= BotSeatPicks.TypeCount; c++) typeChips[c].text = Loc.T(names[c - 1]);
        }

        string TypeWords(int type) =>
            type == BotSeatPicks.Random ? Loc.T("무작위") : Loc.T((typesSword ? BotSeatPicks.SwordNames : BotSeatPicks.RushNames)[type - 1]);

        // Whether the window is wide: the course rows (Pawn Rush), or the tabs in its head (a room with bots' types).
        bool RulesWide => State.PawnRushRoom || BotRoom;
        bool BotRoom => State.PawnRushRoom || State.SwordRoom;

        void SyncBots()
        {
            if (botsPage == null) return;
            bool botRoom = BotRoom;
            if (!botRoom) botsTabOn = false;
            Shown(rulesTabs, botRoom);
            Shown(rulesPage, !botsTabOn);
            Shown(botsPage, botsTabOn);
            string rulesWords = State.PawnRushRoom ? Loc.T("규칙 · 코스") : Loc.T("규칙");
            if (rulesTab.text != rulesWords) rulesTab.text = rulesWords;
            rulesTab.EnableInClassList("load-rule-on", !botsTabOn);
            botsTab.EnableInClassList("load-rule-on", botsTabOn);
            if (!botsTabOn) return;

            if (typesSword != State.SwordRoom) SetTypeWords(State.SwordRoom);
            string picks = State.BotPicks ?? "";
            var seats = State.BotSeats;
            if (botPicked != BotSeatPicks.AllSeats && !seats.Contains(botPicked)) botPicked = BotSeatPicks.AllSeats;
            string note = !State.CanSetRules ? Loc.T("방장이 정해요") : Loc.T("눌러서 바꾸기");
            if (botsNote.text != note) botsNote.text = note;
            Shown(botsEmpty, seats.Count == 0);
            for (int c = 0; c < aiChips.Length; c++)
            {
                bool lit = (c == 0) == State.BotAi;
                aiChips[c].EnableInClassList("load-rule-on", lit);
                aiChips[c].SetEnabled(State.CanSetRules || lit);
            }

            botChips[0].style.display = DisplayStyle.Flex;
            botChips[0].EnableInClassList("load-rule-on", botPicked == BotSeatPicks.AllSeats);
            for (int seat = 0; seat < BotSeatPicks.Seats; seat++)
            {
                var chip = botChips[seat + 1];
                bool there = seats.Contains(seat);
                Shown(chip, there);
                if (!there) continue;
                int type = BotSeatPicks.Type(picks, seat), level = BotSeatPicks.Level(picks, seat);
                string words = Loc.F("{0} BOT {1}", Loc.T(BotSeatPicks.TeamOf(seat) == 0 ? "백" : "흑"), BotSeatPicks.SlotOf(seat) + 1)
                             + " · " + TypeWords(type) + (level == BotSeatPicks.Random ? "" : " · " + Loc.T(BotSeatPicks.LevelNames[level - 1]));
                if (chip.text != words) chip.text = words;
                chip.EnableInClassList("load-rule-on", botPicked == seat);
            }

            // The picked one's type and level lit; for 모든 봇, the one its bots share (every seat, with no bot in the room).
            int sharedType = Shared(picks, seats, false), sharedLevel = Shared(picks, seats, true);
            for (int c = 0; c < typeChips.Length; c++)
            {
                bool on = c == sharedType;
                typeChips[c].EnableInClassList("load-rule-on", on);
                typeChips[c].SetEnabled(State.CanSetRules || on);
            }
            for (int c = 0; c < levelChips.Length; c++)
            {
                bool on = c == sharedLevel;
                levelChips[c].EnableInClassList("load-rule-on", on);
                levelChips[c].SetEnabled(State.CanSetRules || on);
            }
        }

        // The picked seat's type or level, or for 모든 봇 the one all its seats share (-1: they differ).
        int Shared(string picks, List<int> seats, bool level)
        {
            if (botPicked != BotSeatPicks.AllSeats) return level ? BotSeatPicks.Level(picks, botPicked) : BotSeatPicks.Type(picks, botPicked);
            int shared = -1;
            for (int seat = 0; seat < BotSeatPicks.Seats; seat++)
            {
                if (seats.Count > 0 && !seats.Contains(seat)) continue;
                int v = level ? BotSeatPicks.Level(picks, seat) : BotSeatPicks.Type(picks, seat);
                if (shared == -1) shared = v;
                else if (shared != v) return -1;
            }
            return shared;
        }
    }
}

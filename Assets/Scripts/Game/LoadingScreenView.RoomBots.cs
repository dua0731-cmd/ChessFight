using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1124 follow-up (the user 2026-12-20: "방 생성에서 방 설정 누르면 봇 성격 고르는 걸로 해서 만들어"): the bots' page of the
    // room's settings (.RoomSettings.cs). R1147: which bot it is about is one row turned with two arrows ("모든 봇" first,
    // then each bot in the room), and under it the play types and the levels for that one - "무작위" first (drawn as every
    // match does). Pawn Rush rooms offer its seven types, Sword Fight rooms theirs (BotSeatPicks). Only the manager's
    // clicks count (BotPickRequested: the seat or AllSeats, a level or a type, the value); the room keeps the picks
    // ("botpicks") and the physics host's bots play them.
    public sealed partial class LoadingScreenView
    {
        public event Action<int, bool, int> BotPickRequested;

        readonly Button[] typeChips = new Button[BotSeatPicks.TypeCount + 1];
        readonly Button[] levelChips = new Button[BotSeatPicks.LevelCount + 1];
        bool levelsFitted;
        Label botName, botNow;
        Button botBefore, botAfter;
        int botPicked = BotSeatPicks.AllSeats;
        bool typesSword;

        void BuildBots()
        {
            botsPage = Box("rm-page");
            botsPage.Add(Text(Loc.T("바꿀 봇"), "rm-label"));
            var which = Box("rm-bot-which wn");
            var words = Box("rm-slot-words");
            botName = Text("", "rm-bot-name");
            words.Add(botName);
            botNow = Text("", "rm-bot-now");
            words.Add(botNow);
            which.Add(words);
            botBefore = Stepper(MenuMarks.Icon.Prev, () => TurnBot(-1));
            botAfter = Stepper(MenuMarks.Icon.Next, () => TurnBot(1));
            which.Add(botBefore);
            which.Add(botAfter);
            botsPage.Add(which);

            string toggle = "rm-chip " + MenuSound.SoundClass(MenuSound.Kind.Toggle);
            botsPage.Add(Text(Loc.T("성격"), "rm-label"));
            VisualElement line = null;
            for (int c = 0; c <= BotSeatPicks.TypeCount; c++)
            {
                if (c % 2 == 0) { line = Box("rm-picks-row"); botsPage.Add(line); }
                int choice = c;
                typeChips[c] = Press(Loc.T("무작위"), toggle, () => { if (State.CanSetRules) BotPickRequested?.Invoke(botPicked, false, choice); });
                line.Add(typeChips[c]);
            }

            botsPage.Add(Text(Loc.T("수준"), "rm-label"));
            line = Box("rm-picks-row");
            for (int c = 0; c <= BotSeatPicks.LevelCount; c++)
            {
                int choice = c;
                levelChips[c] = Press(c == 0 ? Loc.T("무작위") : Loc.T(BotSeatPicks.LevelNames[c - 1]), toggle,
                                      () => { if (State.CanSetRules) BotPickRequested?.Invoke(botPicked, true, choice); });
                line.Add(levelChips[c]);
            }
            botsPage.Add(line);
            settingsBox.Add(botsPage);
            SetTypeWords(false);
        }

        // The next bot in the room, 모든 봇 between the last and the first.
        void TurnBot(int by)
        {
            var order = new List<int> { BotSeatPicks.AllSeats };
            for (int seat = 0; seat < BotSeatPicks.Seats; seat++) if (State.BotSeats.Contains(seat)) order.Add(seat);
            botPicked = order[Mod(Math.Max(0, order.IndexOf(botPicked)) + by, order.Count)];
        }

        // The type buttons' words for the room's mode.
        void SetTypeWords(bool sword)
        {
            typesSword = sword;
            var names = sword ? BotSeatPicks.SwordNames : BotSeatPicks.RushNames;
            for (int c = 1; c <= BotSeatPicks.TypeCount; c++) typeChips[c].text = Loc.T(names[c - 1]);
        }

        string TypeWords(int type) =>
            type == BotSeatPicks.Random ? Loc.T("무작위") : Loc.T((State.SwordRoom ? BotSeatPicks.SwordNames : BotSeatPicks.RushNames)[type - 1]);

        // What a bot's row says of it: its picks, nothing while both are drawn.
        string BotWords(int seat)
        {
            string picks = State.BotPicks ?? "";
            int type = BotSeatPicks.Type(picks, seat), level = BotSeatPicks.Level(picks, seat);
            string words = type == BotSeatPicks.Random ? "" : TypeWords(type);
            if (level == BotSeatPicks.Random) return words;
            return (words == "" ? "" : words + ", ") + Loc.T(BotSeatPicks.LevelNames[level - 1]);
        }

        void SyncBots()
        {
            if (typesSword != State.SwordRoom) SetTypeWords(State.SwordRoom);
            string picks = State.BotPicks ?? "";
            var seats = State.BotSeats;
            if (botPicked != BotSeatPicks.AllSeats && !seats.Contains(botPicked)) botPicked = BotSeatPicks.AllSeats;
            bool all = botPicked == BotSeatPicks.AllSeats;
            Say(botName, all ? Loc.T("모든 봇") : Loc.F("{0} BOT {1}", Loc.T(BotSeatPicks.TeamOf(botPicked) == 0 ? "백" : "흑"), BotSeatPicks.SlotOf(botPicked) + 1));
            string now = all ? "" : BotWords(botPicked);
            Say(botNow, seats.Count == 0 ? Loc.T("봇이 없습니다") : all ? Loc.T("한꺼번에 바꾸기") : now == "" ? Loc.T("무작위") : now);
            Shown(botBefore, seats.Count > 0);
            Shown(botAfter, seats.Count > 0);

            // The picked one's type and level lit; for 모든 봇, the one its bots share (every seat, with no bot in the room).
            int sharedType = Shared(picks, seats, false), sharedLevel = Shared(picks, seats, true);
            for (int c = 0; c < typeChips.Length; c++) Picked(typeChips[c], c == sharedType, State.CanSetRules);
            for (int c = 0; c < levelChips.Length; c++) Picked(levelChips[c], c == sharedLevel, State.CanSetRules);
            // four in a row: another language's longer words in a smaller letter, once the page has been laid out
            float chip = levelChips[0].layout.width;
            if (!levelsFitted && chip > 0f && levelChips[0].resolvedStyle.fontSize > 0f)
            {
                levelsFitted = true;
                foreach (var button in levelChips) Fit(button, button.text, 14f, chip - 12f, 12f);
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

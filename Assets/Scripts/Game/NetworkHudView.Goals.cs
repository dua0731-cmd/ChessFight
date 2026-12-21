using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129: 도전과제, the approved lobby's third tab (05_Claude_UI_Handoff 03_Goals, interactions.js awards()). Left, the
    // four goals (a medal, the name, what to do, its bar and count or 달성); the one clicked is yellow. Right, its reward:
    // 획득한 보상 when done (its item and 상점에서 보기), 달성 보상 and 미달성 while not.
    // There is no achievement service: the goals and their rewards are the mockup's. Where the game keeps the number - its
    // own record (MatchRecords: random matchmaking's, as the 도감 counts) has Pawn Rush's wins and Sword Fight's knockouts -
    // the count is the player's real one; the other two have none (the game does not count falls into the water), so
    // they keep the mockup's numbers and say 예시. Nothing here grants anything.
    public sealed partial class NetworkHudView
    {
        sealed class Goal
        {
            public string Name, Task, Gift;
            public int Total, Item = -1;            // Item: the shop's sample item it gives, -1 a medal
            public Func<int> Count;                  // null: the mockup's number (Sample) is shown, marked 예시
            public int Sample;
            public int Now => Count != null ? Count() : Sample;
            public bool Done => Now >= Total;
        }

        VisualElement goalsPage, goalRows, goalHero, goalHeroArt;
        Label goalTally, goalOver, goalGift, goalWhat;
        Button goalShopBtn;
        VisualElement goalLocked;
        Label goalLockedText;
        int goalPicked;
        int goalsDrawn = -1;

        static readonly Goal[] goals =
        {
            new Goal { Name = "첫 입수", Task = "상대를 처음으로 물에 빠뜨리기", Total = 1, Sample = 1, Item = 6, Gift = "물방울 스프레이" },
            new Goal { Name = "물귀신", Task = "상대 100명을 물에 빠뜨리기", Total = 100, Sample = 12, Gift = "물귀신 메달" },
            new Goal { Name = "왕좌까지 한걸음", Task = "폰 러쉬에서 10회 승리하기", Total = 10, Gift = "왕관 메달",
                       Count = () => RecordSum(GameModes.KingRush.Key, t => t.Wins) },
            new Goal { Name = "체스판 청소부", Task = "소드 파이트에서 상대 30명 밀어내기", Total = 30, Gift = "장외 메달",
                       Count = () => RecordSum(GameModes.SwordFight.Key, t => t.Knockouts) },
        };

        // A mode's total over its versions (폰 러쉬's 기본 and 개선판), random matchmaking's (the 도감's count).
        static int RecordSum(string card, Func<ModeTotals, int> pick)
        {
            var book = MatchRecords.Book;
            if (book == null) return 0;
            var versions = GameModes.Versions(card);
            if (versions == null) return pick(book.Mode(card));
            int sum = 0;
            foreach (var mode in versions) sum += pick(book.Mode(mode.Key));
            return sum;
        }

        // ---------- build ----------

        void BuildGoals()
        {
            if (lobbyRoot == null || goalsPage != null) return;
            goalsPage = Element("lb-goals", null);
            int at = lbPageBack != null && lbPageBack.parent == lobbyRoot ? lobbyRoot.IndexOf(lbPageBack) + 1 : 0;
            lobbyRoot.Insert(at, goalsPage);

            var head = Element("lb-goals-head", goalsPage);
            Place(head, 63f, 164f, 933f, 50f);
            Text(Loc.T("내 도전과제"), "lb-goals-title", head);
            goalTally = Text("", "lb-goals-tally", head);
            goalRows = Element("lb-goals-rows", goalsPage);
            Place(goalRows, 63f, 241f, 933f, 720f);

            goalHero = Element("lb-goal-hero", goalsPage);
            Place(goalHero, 1172f, 160f, 580f, 780f);
            goalOver = Text("", "lb-goal-over", goalHero);
            var stage = Element("lb-goal-stage", goalHero);
            var rays = Element("lb-img lb-goal-rays", stage);
            rays.style.backgroundImage = new StyleBackground(LobbyArt.Get("rays"));
            goalHeroArt = Element("lb-img lb-goal-art", stage);
            goalGift = Text("", "lb-goal-gift", goalHero);
            goalWhat = Text("", "lb-goal-what", goalHero);
            goalShopBtn = Pressable(Loc.T("상점에서 보기"), "lb-goal-shop snd-open", goalHero, () =>
            {
                var goal = goals[Mathf.Clamp(goalPicked, 0, goals.Length - 1)];
                if (goal.Item >= 0) PreviewShopItem(goal.Item);
            });
            goalShopBtn.name = "lb-goal-shop";
            goalLocked = Element("lb-goal-locked", goalHero);
            goalLockedText = Text("", "lb-goal-locked-text", goalLocked);

            LobbyArt.Type(goalsPage);
            LobbyArt.Lean(goalsPage, 0);
            Show(goalsPage, false);
        }

        // ---------- refresh ----------

        void RefreshGoals()
        {
            if (goalsPage == null) return;
            goalsDrawn = -1;
            DrawGoals();
        }

        void DrawGoals()
        {
            int done = 0;
            int stamp = goalPicked;
            foreach (var goal in goals) { int now = goal.Now; stamp = stamp * 31 + now; if (now >= goal.Total) done++; }
            if (stamp == goalsDrawn) return;
            goalsDrawn = stamp;
            SetLabel(goalTally, Loc.F("{0} / {1} 달성", done, goals.Length));

            foreach (var child in goalRows.Children()) if (child is Button stale) actions.Remove(stale);
            goalRows.Clear();
            for (int i = 0; i < goals.Length; i++) goalRows.Add(GoalRow(i));

            var picked = goals[Mathf.Clamp(goalPicked, 0, goals.Length - 1)];
            bool won = picked.Done;
            SetLabel(goalOver, won ? Loc.T("획득한 보상") : Loc.T("달성 보상"));
            goalHeroArt.style.backgroundImage = new StyleBackground(LobbyArt.Get(won && picked.Item >= 0 ? LobbySample.Picture(picked.Item) : "medal"));
            goalHeroArt.EnableInClassList("lb-goal-medal", !(won && picked.Item >= 0));
            SetLabel(goalGift, Loc.T(picked.Gift));
            int left = Mathf.Max(0, picked.Total - picked.Now);
            SetLabel(goalWhat, won ? Loc.F("{0} 달성 완료", Loc.T(picked.Name)) : Loc.F("{0} · {1}회 남음", Loc.T(picked.Name), left));
            Show(goalShopBtn, won && picked.Item >= 0);
            Show(goalLocked, !(won && picked.Item >= 0));
            SetLabel(goalLockedText, won ? Loc.T("달성 · 메달은 시안 예시예요") : Loc.T("미달성"));
            goalLocked.EnableInClassList("lb-goal-locked-done", won);
        }

        Button GoalRow(int index)
        {
            var goal = goals[index];
            int now = goal.Now;
            bool done = now >= goal.Total;
            var row = Pressable("", "lb-goal snd-toggle", null, () => { goalPicked = index; DrawGoals(); });
            row.name = "lb-goal-" + index;
            row.EnableInClassList("lb-goal-on", index == goalPicked);
            var medal = Element("lb-img lb-goal-medal-icon", row);
            medal.style.backgroundImage = new StyleBackground(LobbyArt.Get("medal"));
            var words = Element("lb-goal-words", row);
            var title = Element("lb-goal-title-row", words);
            Text(Loc.T(goal.Name), "lb-goal-name", title);
            if (goal.Count == null) Text(Loc.T("예시"), "lb-goal-sample", title);
            Text(Loc.T(goal.Task), "lb-goal-task", words);
            if (!done)
            {
                var track = Element("lb-goal-track", words);
                var fill = Element("lb-goal-fill", track);
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(now / (float)goal.Total));
            }
            Text(done ? Loc.T("달성") : now + " / " + goal.Total, "lb-goal-amount", row);
            return row;
        }

        // 도전과제's 상점에서 보기: the shop with that item picked.
        void PreviewShopItem(int item)
        {
            shopKind = -1;
            shopMine = false;
            shopItem = Mathf.Clamp(item, 0, LobbySample.Count - 1);
            shopConfirming = false;
            SetTab(LobbyTab.Shop);
            RefreshShop();
        }

        void TickGoals()
        {
            if (goalsPage != null && Tab == LobbyTab.Goals) DrawGoals();
        }

        // LobbyTabsCapture: the goals with this one picked.
        public void PreviewGoals(int picked)
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            CloseSides();
            goalPicked = Mathf.Clamp(picked, 0, goals.Length - 1);
            SetTab(LobbyTab.Goals);
            RefreshGoals();
        }
    }
}

using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    public sealed partial class NetworkHudView
    {
        static readonly string[] goalNames = { "첫 대국", "다섯 판의 우정", "왕좌까지 한 걸음", "체스판 청소부" };
        static readonly string[] goalTasks = { "경기를 끝까지 한 판 플레이하기", "경기를 끝까지 다섯 판 플레이하기",
            "폰 러쉬에서 10회 승리하기", "소드 파이트에서 상대 3명 밀어내기" };
        VisualElement goalsPage, goalRows, goalHeroArt;
        Label goalTally, goalOver, goalGift, goalWhat;
        int goalPicked, goalsDrawn = -1;

        void BuildGoals()
        {
            if (lobbyRoot == null || goalsPage != null) return;
            goalsPage = CourtPage("lb-goals");
            var head = Element("court-goal-head", goalsPage);
            Place(head, 96, 169, 916, 70);
            LobbyArt.Lean(Text(Loc.T("내 도전과제"), "court-name", head), 14);
            goalTally = Text("", "court-tally", head);
            goalRows = Element("court-goal-list", goalsPage);
            Place(goalRows, 96, 266, 916, 638);
            var hero = Element("court-display", goalsPage);
            Place(hero, 1094, 165, 730, 493);
            Element("court-base", hero);
            goalHeroArt = Element("lb-img court-preview", hero);
            goalOver = Text("", "court-reward-over", goalsPage);
            Place(goalOver, 1094, 673, 730, 46);
            goalGift = Text("", "court-name court-gift", goalsPage);
            LobbyArt.Lean(goalGift, 14);
            Place(goalGift, 1094, 716, 730, 69);
            goalWhat = Text("", "court-hint", goalsPage);
            Place(goalWhat, 1094, 779, 730, 38);
            var see = Pressable("", "court-btn face-primary snd-open", goalsPage,
                () => PreviewShopItem(CourtInventory.Prize(goalPicked)));
            see.name = "lb-goal-shop";
            Place(see, 1275, 825, 369, 82);
            CourtIcon("outfit", see, 36).style.unityBackgroundImageTintColor = LbDark;
            Text(Loc.T("꾸미기에서 보기"), "court-primary", see);
        }

        void RefreshGoals()
        {
            if (goalsPage == null) return;
            CourtCloset.Refresh();
            goalsDrawn = CourtCloset.Version;
            foreach (var child in goalRows.Children()) if (child is Button stale) actions.Remove(stale);
            goalRows.Clear();
            int done = 0;
            for (int i = 0; i < goalNames.Length; i++)
            {
                int index = i, item = CourtInventory.Prize(i);
                int now = CourtCloset.Progress(i), target = CourtInventory.Target(i);
                bool earned = CourtCloset.Owned(item);
                if (earned) done++;
                var row = Pressable("", "court-btn court-goal snd-toggle", goalRows, () => { goalPicked = index; RefreshGoals(); });
                row.name = "lb-goal-" + i;
                row.EnableInClassList("is-on", i == goalPicked);
                row.EnableInClassList("is-earned", earned);
                var thumb = Element("lb-img court-goal-thumb", row);
                thumb.style.backgroundImage = new StyleBackground(LobbyArt.Court(CourtCloset.Picture(item)));
                var words = Element("court-goal-words", row);
                Text(Loc.T(goalNames[i]), "court-goal-name", words);
                Text(Loc.T(goalTasks[i]), "court-goal-task", words);
                var track = Element("court-track", words);
                Element("court-fill", track).style.width = Length.Percent(100f * Mathf.Clamp01(now / (float)target));
                if (earned) CourtIcon("check", row, 21).style.unityBackgroundImageTintColor = i == goalPicked ? LbDark : LbMint;
                Text(earned ? Loc.T("달성") : now + " / " + target, "court-amount", row);
            }
            SetLabel(goalTally, Loc.F("{0} / {1} 달성", done, goalNames.Length));
            int id = CourtInventory.Prize(goalPicked);
            bool won = CourtCloset.Owned(id);
            SetLabel(goalOver, Loc.T(won ? "획득한 보상" : "달성 보상") + "    ·    " + CourtCloset.KindName(CourtCloset.Kind(id)));
            goalHeroArt.style.backgroundImage = new StyleBackground(LobbyArt.Court(CourtCloset.Picture(id)));
            SetLabel(goalGift, CourtCloset.Name(id));
            SetLabel(goalWhat, won ? "" : Loc.F("{0} · {1}회 남음", Loc.T(goalNames[goalPicked]),
                CourtInventory.Target(goalPicked) - CourtCloset.Progress(goalPicked)));
        }

        void PreviewShopItem(int item)
        {
            shopKind = -1;
            shopMine = false;
            shopItem = Mathf.Clamp(item, 0, CourtCloset.Count - 1);
            shopConfirming = false;
            SetTab(LobbyTab.Shop);
        }

        void TickGoals()
        {
            if (goalsPage != null && Tab == LobbyTab.Goals && goalsDrawn != CourtCloset.Version) RefreshGoals();
        }

        public void PreviewGoals(int picked)
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            CloseSides();
            goalPicked = Mathf.Clamp(picked, 0, goalNames.Length - 1);
            SetTab(LobbyTab.Goals);
            RefreshGoals();
        }
    }
}

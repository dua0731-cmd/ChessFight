using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 도전과제 (R1135, from JY-steam's design; the user 2026-12-23: "도전과제 꾸미기 다 넣어주고"): the four challenges on the left -
    // what each asks, how far this player is - and on the right the picked one's prize itself on the page's stand
    // (LobbyStage.Goods.cs). What they take and give: CourtInventory; how far: CourtCloset, from the lifetime record.
    public sealed partial class NetworkHudView
    {
        // By their number in CourtInventory.
        static readonly string[] goalNames = { "첫 대국", "다섯 판의 우정", "왕좌까지 한 걸음", "체스판 청소부" };
        static readonly string[] goalTasks =
        {
            "경기 1판을 끝까지 플레이하기", "경기 5판을 끝까지 플레이하기", "폰 러쉬에서 10회 승리하기", "소드 파이트에서 상대 3명 밀어내기"
        };
        static string GoalName(int goal) => Loc.T(goalNames[goal]);

        sealed class GoalRow
        {
            public Button Root;
            public VisualElement Picture, Tick;
            public SquaresBar Fill;
            public Label Count;
        }

        VisualElement goalsPage;
        readonly GoalRow[] glRows = new GoalRow[CourtInventory.Goals];
        Label glDone, glCap, glPrize, glLeft;
        int goalPicked;

        Vector3 GoalStand() => CourtCloset.Kind(CourtInventory.Prize(goalPicked)) == CourtInventory.Spray ? StandAt(973f, 420f, 172f) : StandAt(973f, 432f, 134f);

        void BuildGoals()
        {
            var stage = Element("gl-stage", goalsPage, PickingMode.Position);
            Turnable(stage);
            stage.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || e.clickCount != 2) return;
                OpenDressOn(CourtInventory.Prize(goalPicked));
                OpenNear();
                nearFrom = LobbyTab.Goals;
            });
            var list = Element("gl-list", goalsPage);
            var head = Element("row gl-head", list);
            Text(Loc.T("내 도전과제"), "pg-title", head);
            glDone = Text("", "pg-chip", head);
            var board = Element("gl-board", list);
            for (int i = 0; i < glRows.Length; i++)
            {
                int index = i;
                var row = glRows[i] = new GoalRow();
                row.Root = Pressable("", i % 2 == 0 ? "pg-card gl-row" : "pg-card gl-row gl-row-dark", board, () => PickGoal(index));
                row.Picture = Element("gl-pic", Element("gl-frame", row.Root));
                var texts = Element("gl-texts", row.Root);
                Text(GoalName(i), "gl-name", texts);
                Text(Loc.T(goalTasks[i]), "gl-task", texts);
                texts.Add(row.Fill = new SquaresBar("gl-fill"));
                var end = Element("row gl-end", row.Root);
                row.Tick = Element("gl-tick", end);
                row.Tick.Add(new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f));
                row.Count = Text("", "gl-count", end);
            }
            Element("gl-foot wn", goalsPage);
            var side = Element("gl-side", goalsPage);
            glCap = Text("", "pg-cap", side);
            glPrize = Text("", "pg-title gl-prize", side);
            glLeft = Text("", "gl-left", side);
            var go = Pressable("", "fb fb-gold gl-go", side, () => OpenDressOn(CourtInventory.Prize(goalPicked)));
            Text(Loc.T("상점에서 보기"), "fb-text", go);
            AddIcon(go, MenuMarks.Icon.Swap);
            BackButton(goalsPage);
        }

        /// <summary>도전과제 with that one picked.</summary>
        public void OpenGoal(int goal)
        {
            if (goal >= 0 && goal < glRows.Length) goalPicked = goal;
            if (Tab == LobbyTab.Goals) PickGoal(goalPicked);
            else SetTab(LobbyTab.Goals);
        }

        void PickGoal(int goal)
        {
            goalPicked = Mathf.Clamp(goal, 0, glRows.Length - 1);
            RefreshGoals();
            if (Tab == LobbyTab.Goals) SetStage();
        }

        // ↑ ↓ the one above and below, Enter the page's button.
        void GoalKeys()
        {
            int by = LegacyKeys.Down(KeyCode.DownArrow) ? 1 : LegacyKeys.Down(KeyCode.UpArrow) ? -1 : 0;
            if (by != 0 && goalPicked + by >= 0 && goalPicked + by < glRows.Length)
            {
                MenuSound.Play(MenuSound.Kind.Item);
                PickGoal(goalPicked + by);
            }
            else if (EnterDown)
            {
                MenuSound.Play(MenuSound.Kind.Tab);
                OpenDressOn(CourtInventory.Prize(goalPicked));
            }
        }

        void RefreshGoals()
        {
            int all = 0;
            for (int i = 0; i < glRows.Length; i++)
            {
                int done = CourtCloset.Progress(i), of = CourtInventory.Target(i);
                bool reached = done >= of;
                if (reached) all++;
                var row = glRows[i];
                Lit(row.Root, i == goalPicked);
                row.Root.EnableInClassList("gl-reached", reached);
                row.Fill.Share = done / (float)of;
                row.Count.text = reached ? Loc.T("달성") : done + " / " + of;
                Show(row.Tick, reached);
                GoodsPictures.Put(row.Picture, CourtInventory.Prize(i));
            }
            glDone.text = Loc.F("{1}개 중 {0}개 달성", all, glRows.Length);
            int prize = CourtInventory.Prize(goalPicked), left = CourtInventory.Target(goalPicked) - CourtCloset.Progress(goalPicked);
            glCap.text = (left <= 0 ? Loc.T("획득한 보상") : Loc.T("달성 보상")) + "  <color=#F3EBDD>"
                + (CourtCloset.Kind(prize) == CourtInventory.Blade ? CourtCloset.Use(prize) : CourtCloset.KindName(CourtCloset.Kind(prize))) + "</color>";
            glPrize.text = CourtCloset.Name(prize);
            glLeft.text = left <= 0 ? Loc.F("{0} 달성 완료", GoalName(goalPicked)) : Loc.F("{0} ({1}회 남음)", GoalName(goalPicked), left);
        }
    }
}

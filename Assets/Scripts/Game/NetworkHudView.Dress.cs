using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 꾸미기 (R1135, from JY-steam's design; the user 2026-12-23: "도전과제 꾸미기 다 넣어주고"): on the left the picked thing as the game
    // itself draws it, on the page's stand (LobbyStage.Goods.cs), with whose it is, its name and the page's one button -
    // 장착하기, 장착 해제, 구매하기 or 도전과제 보기 by how it stands; an emote also has its piece's four Ctrl keys, and a press on one
    // puts it there. On the right every thing there is, twelve a page, by kind and if wanted only the player's own, each
    // pictured from its model (GoodsStudio); a double click on a card, or 크게 보기, shows that thing alone and big
    // (NetworkHudView.Near.cs). What there is, costs and gives: CourtInventory; whose: CourtCloset.
    public sealed partial class NetworkHudView
    {
        const int GoodsPerPage = 12, GoodsColumns = 4;

        sealed class GoodsCard
        {
            public Button Root;
            public VisualElement Art, Picture, Coin, Badge, Piece;
            public MenuMarks.CrownMark Crown;
            public MenuMarks.IconMark Mark;
            public Label Name, State;
            public int Item = -1;
        }

        // The picked thing in words and what can be done with it: the page's left side, and laid out round the thing itself on
        // 크게 보기 (.nr-page).
        sealed class GoodPanel
        {
            public VisualElement Keys, Coin, Piece;
            public Label Use, Name, MainText, Price, Hint, CompareText;
            public Button Main, Cancel, Compare;
            public MenuMarks.IconMark MainMark;
            public readonly Button[] Slots = new Button[CourtInventory.Buttons];
            public readonly Label[] SlotNames = new Label[CourtInventory.Buttons];
        }

        VisualElement dressPage, dsPager;
        GoodPanel dsPanel;
        readonly GoodsCard[] dsCards = new GoodsCard[GoodsPerPage];
        readonly Button[] dsKinds = new Button[CourtInventory.Kinds + 1];
        readonly List<int> dsShown = new List<int>();
        Button dsOwned, dsPrev, dsNext, dsTest;
        Label dsPageText, dsEmpty, dsTestText;
        int dressItem = CourtCloset.Order[0], dressKind = -1, dressPageAt, dressSeen = -1;
        bool dressPlain, dressOwned, dressConfirm;
        int cardPressed = -1;
        float cardPressedAt;
        const float DoubleClick = .42f;

        Vector3 DressStand()
        {
            switch (CourtCloset.Kind(dressItem))
            {
                case CourtInventory.Emote: return StandAt(266f, 396f, 132f);
                case CourtInventory.Ride: return StandAt(266f, 430f, 150f);
                case CourtInventory.Spray: return StandAt(266f, 434f, 178f);
                default: return StandAt(294f, 440f, 136f);   // its sword reaches out to the left
            }
        }

        void BuildDress()
        {
            var stage = Element("ds-stage", dressPage, PickingMode.Position);
            Turnable(stage);
            stage.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0 && e.clickCount == 2) OpenNear(); });
            dsPanel = PanelOf(dressPage);
            KeepIn(dsPanel.Name, 438f, 34f, 20f);
            var near = Pressable("", "fb fb-wood fb-sm ds-near", dressPage, OpenNear);
            Text(Loc.T("크게 보기"), "fb-text", near);
            AddIcon(near, MenuMarks.Icon.Expand);

            var side = Element("ds-side", dressPage);
            var bar = Element("row ds-bar", side);
            var kinds = Element("pg-seg", bar);
            for (int k = 0; k < dsKinds.Length; k++)
            {
                int kind = k - 1;
                dsKinds[k] = Pressable(kind < 0 ? Loc.T("전체") : CourtCloset.KindName(kind), "pg-pick ds-kind", kinds, () => ShowKind(kind));
            }
            dsOwned = Pressable("", "ds-owned", bar, () => { dressOwned = !dressOwned; dressPageAt = 0; RefreshDress(); });
            Element("ds-box", dsOwned).Add(new MenuMarks.IconMark(MenuMarks.Icon.Check, 3f));
            Text(Loc.T("보유만 보기"), "ds-owned-text", dsOwned);

            var grid = Element("ds-grid", side);
            for (int i = 0; i < dsCards.Length; i++)
            {
                var card = dsCards[i] = new GoodsCard();
                card.Root = Pressable("", "pg-card ds-card", grid, () => PressCard(card.Item));
                card.Art = Element("ds-art", card.Root);
                Element("ds-glow", card.Art);
                card.Picture = Element("ds-pic", card.Art);
                card.Badge = Element("ds-badge", card.Art);
                card.Piece = Element("ds-badge-mark", card.Badge);
                card.Name = Text("", "ds-card-name", card.Root);
                KeepIn(card.Name, 148f, 14f, 11f);
                var state = Element("row ds-state", card.Root);
                card.Mark = new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f);
                card.Mark.AddToClassList("ds-mark");
                state.Add(card.Mark);
                card.Coin = Element("ds-card-coin", state);
                card.Crown = new MenuMarks.CrownMark(PieceFigure.Hex(0xF0C766), Color.clear, 0f);
                card.Coin.Add(card.Crown);
                card.State = Text("", "ds-state-text", state);
            }
            dsEmpty = Text(Loc.T("보유한 아이템이 없습니다"), "ds-empty", side);
            dsPager = Element("row ds-pager", side);
            dsPrev = Pressable("‹", "ms-pick rc-page-btn", dsPager, () => TurnDress(-1));
            dsPageText = Text("", "rc-page", dsPager);
            dsNext = Pressable("›", "ms-pick rc-page-btn", dsPager, () => TurnDress(1));
            Text(Loc.T("더블 클릭하면 크게 볼 수 있습니다"), "ds-tip", side);
            if (CourtCloset.TestingEnabled)
            {
                // Editor and development builds: everything unlocked for a look, nothing saved.
                dsTest = Pressable("", "fb fb-dark fb-sm ds-test", dressPage, () => { CourtCloset.ToggleTest(); RefreshDress(); });
                dsTestText = Text("", "fb-text", dsTest);
            }
            BackButton(dressPage);
            BuildNear();
        }

        // Keys, words, button and hint: where each goes is the page's (USS).
        GoodPanel PanelOf(VisualElement page)
        {
            var p = new GoodPanel();
            p.Keys = Element("ds-keys", page);
            for (int k = 0; k < p.Slots.Length; k++)
            {
                int key = k + 1;
                p.Slots[k] = Pressable("", "pg-card ds-slot", p.Keys, () => PutOnKey(key));
                Text("Ctrl+" + key, "a-cap ds-slot-key", p.Slots[k]);
                p.SlotNames[k] = Text("", "ds-slot-name", p.Slots[k]);
            }
            var use = Element("row ds-use", page);
            p.Piece = Element("ds-use-mark", use);
            p.Use = Text("", "pg-cap", use);
            var head = Element("row ds-head", page);
            p.Name = Text("", "pg-title ds-name", head);
            p.Compare = Pressable("", "fb fb-wood fb-sm ds-compare", page, () => { dressPlain = !dressPlain; RefreshDress(); SetStage(); });
            p.CompareText = Text("", "fb-text", p.Compare);
            AddIcon(p.Compare, MenuMarks.Icon.Swap);

            var row = Element("row ds-main-row", page);
            p.Main = Pressable("", "fb fb-gold ds-main", row, PressDress);
            p.MainMark = new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f);
            p.MainMark.AddToClassList("fb-icon");
            p.Main.Add(p.MainMark);
            p.MainText = Text("", "fb-text", p.Main);
            p.Coin = Element("ds-coin", p.Main);
            p.Coin.Add(new MenuMarks.CrownMark(PieceFigure.Hex(0x4A2E12), Color.clear, 0f));
            p.Price = Text("", "ds-price", p.Main);
            p.Cancel = Pressable("", "fb fb-wood ds-cancel", row, () => { dressConfirm = false; RefreshDress(); });
            Text(Loc.T("취소"), "fb-text", p.Cancel);
            p.Hint = Text("", "ds-hint", page);
            return p;
        }

        void OpenDress()
        {
            dressConfirm = dressPlain = false;
            CourtCloset.Refresh();
            RefreshDress();
        }

        /// <summary>꾸미기 with that thing picked.</summary>
        public void OpenDressOn(int item)
        {
            dressKind = -1;
            dressOwned = false;
            dressPlain = false;
            dressItem = item;
            dressPageAt = Mathf.Max(0, System.Array.IndexOf(CourtCloset.Order, item)) / GoodsPerPage;
            if (Tab == LobbyTab.Dress) { OpenDress(); SetStage(); }
            else SetTab(LobbyTab.Dress);
        }

        void ShowKind(int kind)
        {
            dressKind = kind;
            dressPageAt = 0;
            RefreshDress();
            // the first of the kind on the stand, so that what is seen is what was asked for
            if (kind >= 0 && CourtCloset.Kind(dressItem) != kind && dsShown.Count > 0) PickGood(dsShown[0]);
        }

        void TurnDress(int by)
        {
            dressPageAt += by;
            RefreshDress();
        }

        // One press picks it, two show it big.
        void PressCard(int item)
        {
            bool again = item == cardPressed && Time.unscaledTime - cardPressedAt < DoubleClick;
            cardPressed = again ? -1 : item;
            cardPressedAt = Time.unscaledTime;
            PickGood(item);
            if (again) OpenNear();
        }

        void PickGood(int item)
        {
            if (item < 0) return;
            if (item != dressItem) dressPlain = false;
            dressItem = item;
            dressConfirm = false;
            RefreshDress();
            if (Tab == LobbyTab.Dress) SetStage();
        }

        // The page's one button: what it does is what it says (RefreshDress).
        void PressDress()
        {
            Turned();   // it says something else now
            int item = dressItem;
            if (!CourtCloset.Owned(item))
            {
                int goal = CourtInventory.GoalFor(item);
                if (goal >= 0) { OpenGoal(goal); return; }
                if (!dressConfirm) { dressConfirm = true; RefreshDress(); return; }
                dressConfirm = false;
                if (CourtCloset.Buy(item)) ShowToast(Loc.F("{0} 획득", CourtCloset.Name(item)));
            }
            else if (CourtCloset.Kind(item) == CourtInventory.Emote)
            {
                if (CourtCloset.BoundTo(item) > 0)
                {
                    if (CourtCloset.Assign(item, 0)) ShowToast(Loc.T("단축키를 해제했어요"));
                }
                else
                {
                    int free = 1;   // as many keys as a piece has emotes: one is always left
                    while (CourtCloset.Slot(item, free) >= 0) free++;
                    if (CourtCloset.Assign(item, free)) ShowToast(Loc.F("Ctrl + {0}에 지정했어요", free));
                }
            }
            else
            {
                bool on = CourtCloset.Worn(item);
                if (CourtCloset.Wear(item)) ShowToast(Loc.F(on ? "{0} 장착 해제" : "{0} 장착 완료", CourtCloset.Name(item)));
            }
            RefreshDress();
        }

        // One of the keys pressed: the picked emote goes there; one the player does not own yet, what is there is picked.
        void PutOnKey(int key)
        {
            int there = CourtCloset.Slot(dressItem, key);
            if (there == dressItem)
            {
                if (CourtCloset.Assign(dressItem, 0)) ShowToast(Loc.T("단축키를 해제했어요"));
            }
            else if (CourtCloset.Owned(dressItem))
            {
                if (CourtCloset.Assign(dressItem, key)) ShowToast(Loc.F("Ctrl + {0}에 지정했어요", key));
            }
            else if (there >= 0) { PickGood(there); return; }
            RefreshDress();
        }

        // The arrows walk over the cards and its pages, Enter is the page's button.
        void DressKeys()
        {
            if (EnterDown)
            {
                if (!Usable(dsPanel.Main)) return;
                MenuSound.Play(MenuSound.Kind.Confirm);
                PressDress();
                return;
            }
            int by = LegacyKeys.Down(KeyCode.RightArrow) ? 1 : LegacyKeys.Down(KeyCode.LeftArrow) ? -1
                : LegacyKeys.Down(KeyCode.DownArrow) ? GoodsColumns : LegacyKeys.Down(KeyCode.UpArrow) ? -GoodsColumns : 0;
            if (by == 0 || dsShown.Count == 0) return;
            int at = dsShown.IndexOf(dressItem), to = at < 0 ? dressPageAt * GoodsPerPage : at + by;
            if (to < 0 || to >= dsShown.Count) return;
            dressPageAt = to / GoodsPerPage;
            MenuSound.Play(MenuSound.Kind.Piece);
            PickGood(dsShown[to]);
        }

        void RefreshDress()
        {
            if (dressPage == null) return;
            dressSeen = CourtCloset.Version;
            dsShown.Clear();
            foreach (int item in CourtCloset.Shelf(dressKind))
                if (!dressOwned || CourtCloset.Owned(item)) dsShown.Add(item);
            int pages = Mathf.Max(1, (dsShown.Count + GoodsPerPage - 1) / GoodsPerPage);
            dressPageAt = Mathf.Clamp(dressPageAt, 0, pages - 1);
            for (int k = 0; k < dsKinds.Length; k++) Lit(dsKinds[k], k - 1 == dressKind);
            dsOwned.EnableInClassList("ds-owned-on", dressOwned);
            for (int i = 0; i < dsCards.Length; i++)
            {
                int at = dressPageAt * GoodsPerPage + i;
                var card = dsCards[i];
                card.Item = at < dsShown.Count ? dsShown[at] : -1;
                card.Root.style.visibility = card.Item >= 0 ? Visibility.Visible : Visibility.Hidden;
                if (card.Item >= 0) Good(card);
            }
            // the next page's pictures while there is nothing else to do
            for (int i = 0; i < GoodsPerPage; i++)
            {
                int at = (dressPageAt + 1) * GoodsPerPage + i;
                if (at < dsShown.Count) GoodsPictures.Ahead(dsShown[at]);
            }
            Show(dsEmpty, dsShown.Count == 0);
            Show(dsPager, pages > 1);
            dsPageText.text = (dressPageAt + 1) + " / " + pages;
            Enable(dsPrev, dressPageAt > 0);
            Enable(dsNext, dressPageAt < pages - 1);
            FillPanel(dsPanel);
            if (nearOpen) RefreshNear();
            if (dsTest != null)
            {
                dsTestText.text = CourtCloset.InTest ? Loc.T("개발자 체험 중 · 전체 해금") : Loc.T("개발자 체험 · 전체 해금하기");
                dsTest.EnableInClassList("ds-test-on", CourtCloset.InTest);
            }
        }

        void Good(GoodsCard card)
        {
            int item = card.Item, kind = CourtCloset.Kind(item);
            Lit(card.Root, item == dressItem);
            for (int k = 0; k < CourtInventory.Kinds; k++) card.Art.EnableInClassList("ds-kind-" + k, k == kind);
            GoodsPictures.Put(card.Picture, item);
            bool whose = CourtCloset.PieceOf(item, out var piece);
            Show(card.Badge, whose);
            if (whose) SetIcon(card.Piece, piece, 0);
            card.Name.text = CourtCloset.Name(item);
            bool owned = CourtCloset.Owned(item), worn = owned && CourtCloset.Worn(item), goal = !owned && CourtInventory.GoalFor(item) >= 0;
            card.State.text = StateOf(item);
            Show(card.Mark, worn || goal);
            card.Mark.Set(worn ? MenuMarks.Icon.Check : MenuMarks.Icon.Trophy);
            Show(card.Coin, !owned && !goal);
            card.Crown.Set(PieceFigure.Hex(item == dressItem ? 0x9C6A1E : 0xF0C766), Color.clear);
            card.Root.EnableInClassList("ds-worn", worn);
            card.Root.EnableInClassList("ds-have", owned && !worn);
        }

        // How it stands with the player: on, had, a challenge's prize, or its price.
        static string StateOf(int item)
        {
            if (CourtCloset.Owned(item))
                return !CourtCloset.Worn(item) ? Loc.T("보유") : CourtCloset.Kind(item) == CourtInventory.Emote ? "Ctrl + " + CourtCloset.BoundTo(item) : Loc.T("장착 중");
            return CourtInventory.GoalFor(item) >= 0 ? Loc.T("도전과제") : CourtCloset.Price(item);
        }

        // The picked thing's keys, its words and the button.
        void FillPanel(GoodPanel p)
        {
            int item = dressItem, kind = CourtCloset.Kind(item), cost = CourtInventory.Cost(item);
            bool owned = CourtCloset.Owned(item), worn = owned && CourtCloset.Worn(item), emote = kind == CourtInventory.Emote;
            bool goal = !owned && CourtInventory.GoalFor(item) >= 0, poor = !owned && !goal && CourtCloset.Balance < cost;
            bool whose = CourtCloset.PieceOf(item, out var piece);
            Show(p.Piece, whose);
            if (whose) SetIcon(p.Piece, piece, 0);
            p.Use.text = CourtCloset.Use(item);
            p.Name.text = CourtCloset.Name(item);
            Show(p.Compare, kind == CourtInventory.Blade);
            p.CompareText.text = dressPlain ? Loc.T("스킨 보기") : Loc.T("기본 칼 보기");
            Show(p.Keys, emote);
            for (int k = 0; emote && k < p.Slots.Length; k++)
            {
                int there = CourtCloset.Slot(item, k + 1);
                string named = there >= 0 ? CourtCloset.Name(there) : Loc.T("빈칸");
                p.SlotNames[k].text = named;
                p.SlotNames[k].EnableInClassList("ds-slot-two", Units(named) > 11);   // on two lines
                p.Slots[k].EnableInClassList("ds-slot-free", there < 0);
                Lit(p.Slots[k], there == item);
            }

            if (owned || goal || poor) dressConfirm = false;
            Show(p.Cancel, dressConfirm);
            Enable(p.Main, !poor);
            p.MainText.text = goal ? Loc.T("도전과제 보기") : !owned ? dressConfirm ? Loc.T("구매 확인") : Loc.T("구매하기")
                : worn ? Loc.T("장착 해제") : Loc.T("장착하기");
            p.Main.EnableInClassList("ds-main-quiet", worn);
            p.MainMark.Set(goal ? MenuMarks.Icon.Trophy : MenuMarks.Icon.Check);
            Show(p.MainMark, goal || (owned && !worn));
            Show(p.Coin, !owned && !goal);
            Show(p.Price, !owned && !goal);
            p.Price.text = cost.ToString();

            p.Hint.text = poor ? Loc.T("왕관이 부족합니다. 경기를 끝까지 하면 왕관 1개를 받습니다.")
                : dressConfirm ? Loc.F("구매 후 남는 왕관 {0}개", CourtCloset.Balance - cost)
                : goal ? Loc.T(goalTasks[CourtInventory.GoalFor(item)])
                : emote ? owned ? "" : Loc.T("구매하면 빈 단축키에 바로 지정됩니다")
                : kind == CourtInventory.Blade ? Loc.F("소드 파이트에서 {0}의 칼에 적용됩니다", Loc.T(ChessPieces.Name(piece)))
                : kind == CourtInventory.Ride ? item == 5 ? Loc.T("물에 빠지면 저절로 탑니다 · R 출발점으로") : Loc.F("{0} 타기 · 내리기   W·S 전후진   A·D 조향   Shift 가속", GameSettings.KeyCap(GameKey.YardRide))
                : kind == CourtInventory.Spray ? Loc.F("{0} 키로 발밑에 남깁니다", GameSettings.KeyCap(GameKey.Spray)) : "";
            p.Hint.EnableInClassList("ds-hint-bad", poor);
        }
    }
}

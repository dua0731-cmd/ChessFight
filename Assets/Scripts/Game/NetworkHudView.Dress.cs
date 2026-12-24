using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 꾸미기 (R1135, from JY-steam's design; the user 2026-12-23: "도전과제 꾸미기 다 넣어주고"): on the left the picked thing as the game
    // itself draws it, on the page's stand (LobbyStage.Goods.cs), with whose it is, its name and the page's one button -
    // 장착하기, 장착 해제, 구매하기 or 도전과제 보기 by how it stands; an emote also has its piece's four Ctrl keys, and a press on one
    // puts it there. On the right every thing there is, three rows a page, by kind and if wanted only the player's own. A row is one
    // piece's swords or emotes, or the rides, or the sprays, with whose it is on the plate before it (the user 2026-12-23: "칼 스킨과
    // 감정표현을 기물마다 레이아웃이 배치 됐으면 ... 확실하게 구분을 해줘"). Each is pictured from its model (GoodsStudio); a double click on a card, or 크게 보기, shows that thing alone and big
    // (NetworkHudView.Near.cs). What there is, costs and gives: CourtInventory; whose: CourtCloset.
    public sealed partial class NetworkHudView
    {
        const int ShelfRows = 3, RowCards = CourtInventory.Buttons;   // a piece has as many emotes as keys

        sealed class GoodsCard
        {
            public Button Root;
            public VisualElement Art, Picture, Coin;
            public MenuMarks.CrownMark Crown;
            public MenuMarks.IconMark Mark;
            public Label Name, State;
            public int Item = -1;
        }

        sealed class GoodsRow
        {
            public VisualElement Root, Piece;
            public Label Whose, Kind;
            public bool Narrow;
            public readonly GoodsCard[] Cards = new GoodsCard[RowCards];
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
        readonly GoodsRow[] dsRows = new GoodsRow[ShelfRows];
        readonly Button[] dsKinds = new Button[CourtInventory.Kinds + 1];
        readonly List<int> dsShown = new List<int>();
        readonly List<List<int>> dsShelf = new List<List<int>>();   // the same, row by row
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
            var purse = Element("row ds-purse", dressPage);
            Element("a-crown", purse).Add(new MenuMarks.CrownMark(PieceFigure.Hex(0xF0C766), Color.clear, 0f));
            purseCount = Text("0", "ds-purse-count", purse);   // (NetworkHudView.Front.cs: with every change of the closet)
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
                int kind = k == 0 ? -1 : CourtCloset.KindOrder[k - 1];
                dsKinds[k] = Pressable(kind < 0 ? Loc.T("전체") : CourtCloset.KindName(kind), "pg-pick ds-kind", kinds, () => ShowKind(kind));
            }
            dsOwned = Pressable("", "ds-owned", bar, () => { dressOwned = !dressOwned; dressPageAt = 0; RefreshDress(); });
            Element("ds-box", dsOwned).Add(new MenuMarks.IconMark(MenuMarks.Icon.Check, 3f));
            Text(Loc.T("보유만 보기"), "ds-owned-text", dsOwned);

            var grid = Element("ds-grid", side);
            for (int r = 0; r < dsRows.Length; r++)
            {
                var row = dsRows[r] = new GoodsRow();
                row.Root = Element("ds-row", grid);
                var plate = Element("ds-plate", row.Root);
                row.Piece = Element("ds-plate-mark", plate);
                row.Whose = Text("", "ds-plate-name", plate);
                KeepIn(row.Whose, 78f, 18f, 11f);
                row.Kind = Text("", "ds-plate-kind", plate);
                KeepIn(row.Kind, 78f, 12f, 9f);
                for (int i = 0; i < row.Cards.Length; i++) row.Cards[i] = CardOf(row);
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

        GoodsCard CardOf(GoodsRow row)
        {
            var card = new GoodsCard();
            card.Root = Pressable("", "pg-card ds-card", row.Root, () => PressCard(card.Item));
            card.Art = Element("ds-art", card.Root);
            Element("ds-glow", card.Art);
            card.Picture = Element("ds-pic", card.Art);
            card.Name = Text("", "ds-card-name", card.Root);
            KeepIn(card.Name, () => row.Narrow ? 98f : 172f, 14f, 11f);
            var state = Element("row ds-state", card.Root);
            card.Mark = new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f);
            card.Mark.AddToClassList("ds-mark");
            state.Add(card.Mark);
            card.Coin = Element("ds-card-coin", state);
            card.Crown = new MenuMarks.CrownMark(PieceFigure.Hex(0xF0C766), Color.clear, 0f);
            card.Coin.Add(card.Crown);
            card.State = Text("", "ds-state-text", state);
            return card;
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
            FillShelf();
            dressPageAt = PageOf(item);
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

        // What the kind and 보유만 보기 leave, and its rows: a new one for each piece, for each kind, and when one is full.
        void FillShelf()
        {
            dsShown.Clear();
            dsShelf.Clear();
            int kindAt = -1, most = 0;
            var pieceAt = PieceKind.Pawn;
            foreach (int item in CourtCloset.Shelf(dressKind))
            {
                if (dressOwned && !CourtCloset.Owned(item)) continue;
                int kind = CourtCloset.Kind(item);
                CourtCloset.PieceOf(item, out var piece);
                if (dsShelf.Count == 0 || kind != kindAt || piece != pieceAt || dsShelf[dsShelf.Count - 1].Count == most)
                    dsShelf.Add(new List<int>());
                kindAt = kind;
                pieceAt = piece;
                most = kind == CourtInventory.Emote ? RowCards : 3;
                dsShelf[dsShelf.Count - 1].Add(item);
                dsShown.Add(item);
            }
        }

        int RowOf(int item) => dsShelf.FindIndex(row => row.Contains(item));
        int PageOf(int item) => Mathf.Max(0, RowOf(item)) / ShelfRows;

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
                if (goal >= 0) { MenuSound.Play(MenuSound.Kind.Tab); OpenGoal(goal); return; }
                if (!dressConfirm) { MenuSound.Play(MenuSound.Kind.Confirm); dressConfirm = true; RefreshDress(); return; }
                dressConfirm = false;
                bool bought = CourtCloset.Buy(item);
                MenuSound.Play(bought ? MenuSound.Kind.Buy : MenuSound.Kind.Error);
                if (bought) ShowToast(Loc.F("{0} 획득", CourtCloset.Name(item)));
            }
            else if (CourtCloset.Kind(item) == CourtInventory.Emote)
            {
                MenuSound.Play(MenuSound.Kind.Wear);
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
                MenuSound.Play(MenuSound.Kind.Wear);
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
                MenuSound.Play(MenuSound.Kind.Wear);
                if (CourtCloset.Assign(dressItem, 0)) ShowToast(Loc.T("단축키를 해제했어요"));
            }
            else if (CourtCloset.Owned(dressItem))
            {
                MenuSound.Play(MenuSound.Kind.Wear);
                if (CourtCloset.Assign(dressItem, key)) ShowToast(Loc.F("Ctrl + {0}에 지정했어요", key));
            }
            else if (there >= 0) { MenuSound.Play(MenuSound.Kind.Item); PickGood(there); return; }
            RefreshDress();
        }

        // The arrows walk over the cards and its pages, Enter is the page's button.
        void DressKeys()
        {
            if (EnterDown)
            {
                if (!Usable(dsPanel.Main)) return;
                PressDress();   // (its sound too)
                return;
            }
            int by = LegacyKeys.Down(KeyCode.RightArrow) ? 1 : LegacyKeys.Down(KeyCode.LeftArrow) ? -1 : 0;
            int down = LegacyKeys.Down(KeyCode.DownArrow) ? 1 : LegacyKeys.Down(KeyCode.UpArrow) ? -1 : 0;
            if ((by == 0 && down == 0) || dsShown.Count == 0) return;
            int row = RowOf(dressItem), to;
            if (row < 0) to = dsShelf[dressPageAt * ShelfRows][0];   // not among these: the first there is to see
            else if (by != 0)
            {
                int at = dsShown.IndexOf(dressItem) + by;
                if (at < 0 || at >= dsShown.Count) return;
                to = dsShown[at];
            }
            else
            {
                if (row + down < 0 || row + down >= dsShelf.Count) return;
                var next = dsShelf[row + down];
                to = next[Mathf.Min(dsShelf[row].IndexOf(dressItem), next.Count - 1)];
            }
            dressPageAt = PageOf(to);
            MenuSound.Play(MenuSound.Kind.Item);
            PickGood(to);
        }

        void RefreshDress()
        {
            if (dressPage == null) return;
            dressSeen = CourtCloset.Version;
            FillShelf();
            int pages = Mathf.Max(1, (dsShelf.Count + ShelfRows - 1) / ShelfRows);
            dressPageAt = Mathf.Clamp(dressPageAt, 0, pages - 1);
            for (int k = 0; k < dsKinds.Length; k++) Lit(dsKinds[k], (k == 0 ? -1 : CourtCloset.KindOrder[k - 1]) == dressKind);
            dsOwned.EnableInClassList("ds-owned-on", dressOwned);
            for (int r = 0; r < dsRows.Length; r++)
            {
                int at = dressPageAt * ShelfRows + r;
                Show(dsRows[r].Root, at < dsShelf.Count);
                if (at < dsShelf.Count) Goods(dsRows[r], dsShelf[at]);
            }
            // the next page's pictures while there is nothing else to do
            for (int at = (dressPageAt + 1) * ShelfRows; at < Mathf.Min(dsShelf.Count, (dressPageAt + 2) * ShelfRows); at++)
                foreach (int item in dsShelf[at]) GoodsPictures.Ahead(item);
            Show(dsEmpty, dsShown.Count == 0);
            Show(dsPager, pages > 1);
            dsPageText.text = (dressPageAt + 1) + " / " + pages;
            Enable(dsPrev, dressPageAt > 0);
            Enable(dsNext, dressPageAt < pages - 1);
            FillPanel(dsPanel);
            if (nearOpen) RefreshNear();
            if (dsTest != null)
            {
                dsTestText.text = CourtCloset.InTest ? Loc.T("개발자 체험 중 (전체 해금)") : Loc.T("개발자 체험으로 전체 해금");
                dsTest.EnableInClassList("ds-test-on", CourtCloset.InTest);
            }
        }

        // A row: the plate says whose, a piece's or everyone's; what they are only on 전체, for the picked kind above says it already
        // (the user 2026-12-23: "굳이 킹 밑에 칼 스킨이라고 표시 할 이유가 없고 감정 표현도 마찬가지").
        void Goods(GoodsRow row, List<int> items)
        {
            int kind = CourtCloset.Kind(items[0]);
            bool whose = CourtCloset.PieceOf(items[0], out var piece);
            row.Narrow = kind == CourtInventory.Emote;
            row.Root.EnableInClassList("ds-narrow", row.Narrow);
            Show(row.Piece, whose);
            if (whose) SetIcon(row.Piece, piece, 0);
            row.Whose.text = whose ? Loc.T(ChessPieces.Name(piece)) : CourtCloset.KindName(kind);
            bool both = whose && dressKind < 0;
            Show(row.Kind, both);
            if (both) row.Kind.text = CourtCloset.KindName(kind);
            for (int i = 0; i < row.Cards.Length; i++)
            {
                var card = row.Cards[i];
                card.Item = i < items.Count ? items[i] : -1;
                Show(card.Root, card.Item >= 0);
                if (card.Item >= 0) Good(card);
            }
        }

        void Good(GoodsCard card)
        {
            int item = card.Item, kind = CourtCloset.Kind(item);
            Lit(card.Root, item == dressItem);
            for (int k = 0; k < CourtInventory.Kinds; k++) card.Art.EnableInClassList("ds-kind-" + k, k == kind);
            GoodsPictures.Put(card.Picture, item);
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
                : kind == CourtInventory.Ride ? item == 5 ? Loc.T("물에 빠지면 저절로 탑니다. R 키로 출발점에 돌아갑니다.") : Loc.F("{0} 타고 내리기   W S 앞뒤로   A D 방향   Shift 가속", GameSettings.KeyCap(GameKey.YardRide))
                : kind == CourtInventory.Spray ? Loc.F("{0} 키로 발밑에 남깁니다", GameSettings.KeyCap(GameKey.Spray)) : "";
            p.Hint.EnableInClassList("ds-hint-bad", poor);
        }
    }
}

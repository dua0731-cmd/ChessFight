using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 꾸미기 (R1135, from JY-steam's design; the user 2026-12-23: "도전과제 꾸미기 다 넣어주고"): on the left the picked thing as the game
    // itself draws it, on the page's stand (LobbyStage.Goods.cs), with whose it is, its name and the page's one button -
    // 장착하기, 장착 해제, 구매하기 or 도전과제 보기 by how it stands; an emote also has its piece's four Ctrl keys, and a press on one
    // puts it there. On the right every thing there is, laid out as a chessboard is (R1185; the user 2026-12-28: "캐릭터랑 아이템들이 눈에
    // 띄어야 해"): a page of swords and one of emotes, a column a piece with its name over it (2026-12-23: "기물마다 레이아웃이 배치
    // 됐으면 ... 확실하게 구분을 해줘") and a row a set, then the rides and the sprays. 보유만 보기 leaves the others' squares empty, so each
    // thing keeps its place. Each is pictured from its model (GoodsStudio); a double click on one, or 크게 보기, shows it alone and big
    // (NetworkHudView.Near.cs). What there is, costs and gives: CourtInventory; whose: CourtCloset.
    public sealed partial class NetworkHudView
    {
        const int ShelfColumns = CourtInventory.SwordPieces, WideColumns = 3;

        sealed class GoodsCard
        {
            public Button Root;
            public VisualElement Picture, Coin;
            public MenuMarks.CrownMark Crown;
            public MenuMarks.IconMark Mark;
            public Label Name, State;
            public int Item;
            public bool Pictured;
        }

        // The things of one kind on their squares, row by row.
        sealed class ShelfSection
        {
            public VisualElement Root;
            public int Kind, Columns;
            public readonly List<GoodsCard> Cards = new List<GoodsCard>();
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
        readonly List<ShelfSection> dsSections = new List<ShelfSection>();   // in KindOrder
        readonly Button[] dsKinds = new Button[CourtInventory.Kinds + 1];
        readonly List<int> dsShown = new List<int>();   // what may be picked, page after page
        Button dsOwned, dsPrev, dsNext, dsTest;
        Label dsPageText, dsEmpty, dsTestText;
        int dressItem = CourtCloset.Order[0], dressKind = -1, dressPageAt, dressSeen = -1;
        bool dressPlain, dressOwned, dressConfirm;
        int cardPressed = -1;
        float cardPressedAt;
        const float DoubleClick = .42f, WheelRest = .25f;
        float shelfWheeledAt = -1f;

        Vector3 DressStand()
        {
            switch (CourtCloset.Kind(dressItem))
            {
                case CourtInventory.Emote: return StandAt(300f, 478f, 152f);
                case CourtInventory.Ride: return StandAt(300f, 540f, 184f);
                case CourtInventory.Spray: return StandAt(300f, 540f, 214f);
                default: return StandAt(324f, 542f, 168f);   // its sword reaches out to the left
            }
        }

        void BuildDress()
        {
            var stage = Element("ds-stage", dressPage, PickingMode.Position);
            Turnable(stage);
            stage.RegisterCallback<PointerDownEvent>(e => { if (e.button == 0 && e.clickCount == 2) OpenNear(); });
            Element("ds-foot wn", dressPage);
            dsPanel = PanelOf(dressPage);
            KeepIn(dsPanel.Name, () => dressConfirm ? 200f : 290f, 26f, 15f);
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

            var board = Element("ds-board", side, PickingMode.Position);
            board.RegisterCallback<WheelEvent>(e =>
            {
                if (Mathf.Abs(e.delta.y) <= 0f || Time.unscaledTime - shelfWheeledAt < WheelRest) return;
                shelfWheeledAt = Time.unscaledTime;
                TurnDress(e.delta.y > 0f ? 1 : -1);
                e.StopPropagation();
            });
            foreach (int kind in CourtCloset.KindOrder) dsSections.Add(SectionOf(kind, board));
            dsEmpty = Text(Loc.T("보유한 아이템이 없습니다"), "ds-empty", board);
            dsPager = Element("row ds-pager", side);
            dsPrev = Pressable("‹", "ms-pick rc-page-btn", dsPager, () => TurnDress(-1));
            dsPageText = Text("", "rc-page", dsPager);
            dsNext = Pressable("›", "ms-pick rc-page-btn", dsPager, () => TurnDress(1));
            if (CourtCloset.TestingEnabled)
            {
                // Editor and development builds: everything unlocked for a look, nothing saved.
                dsTest = Pressable("", "fb fb-dark fb-sm ds-test", dressPage, () => { CourtCloset.ToggleTest(); RefreshDress(); });
                dsTestText = Text("", "fb-text", dsTest);
            }
            BackButton(dressPage);
            BuildNear();
        }

        // A kind's squares under its name: the swords and the emotes a column a piece, the rides and the sprays three wide ones.
        ShelfSection SectionOf(int kind, VisualElement board)
        {
            var section = new ShelfSection { Kind = kind, Columns = kind == CourtInventory.Blade || kind == CourtInventory.Emote ? ShelfColumns : WideColumns };
            section.Root = Element("ds-section ds-of-" + kind, board);
            Text(CourtCloset.KindName(kind), "ds-section-title", section.Root);
            var items = Squares(kind);
            if (section.Columns == ShelfColumns)
            {
                var heads = Element("row ds-heads", section.Root);
                for (int c = 0; c < section.Columns; c++)
                {
                    CourtCloset.PieceOf(items[c], out var piece);
                    var head = Element("row ds-of-piece", heads);
                    SetIcon(Element("ds-of-mark", head), piece, 0);
                    KeepIn(Text(Loc.T(ChessPieces.Name(piece)), "ds-of-name", head), 96f, 13f, 10f);
                }
            }
            var squares = Element("ds-squares", section.Root);
            for (int i = 0; i < items.Count; i++)
                section.Cards.Add(CardOf(items[i], (i / section.Columns + i % section.Columns) % 2 == 1, section.Columns == WideColumns ? 196f : 118f, squares));
            return section;
        }

        // Which thing is on which square, row by row: a set of swords or the emotes' first, second ... of every piece.
        static List<int> Squares(int kind)
        {
            var shelf = CourtCloset.Shelf(kind);
            var pieces = new List<PieceKind>();
            foreach (int item in shelf) if (CourtCloset.PieceOf(item, out var piece) && !pieces.Contains(piece)) pieces.Add(piece);
            if (pieces.Count < ShelfColumns) return new List<int>(shelf);
            var squares = new List<int>();
            for (int row = 0; squares.Count < shelf.Length; row++)
                foreach (var piece in pieces)
                {
                    int seen = 0;
                    foreach (int item in shelf) if (CourtCloset.PieceOf(item, out var whose) && whose == piece && seen++ == row) squares.Add(item);
                }
            return squares;
        }

        GoodsCard CardOf(int item, bool dark, float wide, VisualElement parent)
        {
            var card = new GoodsCard { Item = item };
            card.Root = Pressable("", "pg-card ds-card" + (dark ? " ds-card-dark" : ""), parent, () => PressCard(card.Item));
            card.Picture = Element("ds-pic", card.Root);
            card.Name = Text(CourtCloset.Name(item), "ds-card-name", card.Root);
            KeepIn(card.Name, wide, 13f, 10f);
            var state = Element("row ds-state", card.Root);
            card.Mark = new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f);
            card.Mark.AddToClassList("ds-mark");
            state.Add(card.Mark);
            card.Coin = Element("ds-card-coin", state);
            card.Crown = new MenuMarks.CrownMark(PieceFigure.Hex(0xFFD95E), Color.clear, 0f);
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

        // What the kind and 보유만 보기 leave, page after page.
        void FillShelf()
        {
            dsShown.Clear();
            foreach (var section in dsSections)
            {
                if (dressKind >= 0 && section.Kind != dressKind) continue;
                foreach (var card in section.Cards) if (!dressOwned || CourtCloset.Owned(card.Item)) dsShown.Add(card.Item);
            }
        }

        // 전체 is three pages: the swords, the emotes, the rides with the sprays. A kind alone is one.
        static int PageOfKind(int kind) => kind == CourtInventory.Blade ? 0 : kind == CourtInventory.Emote ? 1 : 2;
        int ShelfPages => dressKind < 0 ? 3 : 1;
        int PageOf(int item) => dressKind < 0 ? PageOfKind(CourtCloset.Kind(item)) : 0;
        bool OnPage(int kind) => dressKind < 0 ? PageOfKind(kind) == dressPageAt : kind == dressKind;

        void TurnDress(int by)
        {
            int to = Mathf.Clamp(dressPageAt + by, 0, ShelfPages - 1);
            if (to == dressPageAt) return;
            dressPageAt = to;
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
            int to = dsShown.IndexOf(dressItem);
            if (to < 0) to = dsShown[0];   // not among these: the first there is to see
            else if (by != 0)
            {
                if (to + by < 0 || to + by >= dsShown.Count) return;
                to = dsShown[to + by];
            }
            else
            {
                // the next square of its column with something to pick, then the next section's
                int s = dsSections.FindIndex(x => x.Kind == CourtCloset.Kind(dressItem)), at = dsSections[s].Cards.FindIndex(c => c.Item == dressItem), found = -1;
                int column = at % dsSections[s].Columns;
                for (int i = at + down * dsSections[s].Columns; found < 0; i += down * dsSections[s].Columns)
                {
                    while (i < 0 || i >= dsSections[s].Cards.Count)
                    {
                        s += down;
                        if (s < 0 || s >= dsSections.Count || (dressKind >= 0 && dsSections[s].Kind != dressKind)) return;
                        int columns = dsSections[s].Columns, count = dsSections[s].Cards.Count;
                        column = Mathf.Min(column, columns - 1);
                        i = down > 0 ? column : (count - 1) / columns * columns + column;
                        if (i >= count) i -= columns;
                    }
                    if (dsShown.Contains(dsSections[s].Cards[i].Item)) found = dsSections[s].Cards[i].Item;
                }
                to = found;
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
            int pages = ShelfPages, here = 0;
            dressPageAt = Mathf.Clamp(dressPageAt, 0, pages - 1);
            for (int k = 0; k < dsKinds.Length; k++) Lit(dsKinds[k], (k == 0 ? -1 : CourtCloset.KindOrder[k - 1]) == dressKind);
            dsOwned.EnableInClassList("ds-owned-on", dressOwned);
            foreach (var section in dsSections)
            {
                bool on = OnPage(section.Kind);
                Show(section.Root, on);
                if (on) foreach (var card in section.Cards) if (Good(card)) here++;
            }
            Show(dsEmpty, here == 0);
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

        // A square: false when it is left empty (보유만 보기, and this one is not the player's).
        bool Good(GoodsCard card)
        {
            int item = card.Item;
            bool owned = CourtCloset.Owned(item), worn = owned && CourtCloset.Worn(item), goal = !owned && CourtInventory.GoalFor(item) >= 0, there = owned || !dressOwned;
            card.Root.EnableInClassList("ds-card-out", !there);
            Enable(card.Root, there);
            Lit(card.Root, there && item == dressItem);
            if (!there) return false;
            if (!card.Pictured) { card.Pictured = true; GoodsPictures.Put(card.Picture, item); }
            card.Name.text = CourtCloset.Name(item);
            card.State.text = owned || goal ? StateOf(item) : CourtInventory.Cost(item).ToString();
            Show(card.Mark, worn || goal);
            card.Mark.Set(worn ? MenuMarks.Icon.Check : MenuMarks.Icon.Trophy);
            Show(card.Coin, !owned && !goal);
            card.Crown.Set(PieceFigure.Hex(item == dressItem ? 0x7A4300 : 0xFFD95E), Color.clear);
            card.Root.EnableInClassList("ds-worn", worn);
            card.Root.EnableInClassList("ds-have", owned && !worn);
            return true;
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

            p.Hint.text = poor ? Loc.F("왕관이 {0}개 부족합니다", cost - CourtCloset.Balance)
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

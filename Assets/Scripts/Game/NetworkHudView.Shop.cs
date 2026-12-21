using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // RagdollLab registers the game's animation players at startup. The UI owns their lifetime.
    public interface ICourtPerformance : IDisposable
    {
        RenderTexture Texture { get; }
        void Advance();
    }

    public static class CourtTheatre
    {
        public static Func<PieceKind, int, ICourtPerformance> Create;
    }

    public sealed partial class NetworkHudView
    {
        VisualElement shopPage, shopStage, shopGear, shopShelf, shopKinds, shopMineBox;
        Label shopUse, shopName, shopActText, shopPrimaryText, shopBalance, shopHint;
        Button shopAct, shopPrimary, shopNevermind, shopMineBtn;
        readonly List<Button> shopKindButtons = new List<Button>();
        bool shopConfirming, shopMine, shopCompare;
        int shopKind = -1, shopItem = 1, shopDrawn = -1, shopDrawnFor = -1;
        string shopBuyer;
        readonly List<Button> shopKeys = new List<Button>();
        ICourtPerformance shopPlayer;
        int shopPlaying = -1, shopKey, shopOffset;
        const int PageSize = 12;
        readonly List<int> stock = new List<int>();
        readonly List<Label> slotNames = new List<Label>();
        Button shopPrev, shopNext;
        Label shopNumbers, shopDev;
        bool ShopConfirming => shopConfirming && Tab == LobbyTab.Shop;

        static void Place(VisualElement element, float x, float y, float w, float h)
        {
            element.style.position = Position.Absolute;
            element.style.left = D(x);
            element.style.top = D(y);
            element.style.width = D(w);
            element.style.height = D(h);
        }

        VisualElement CourtPage(string classes)
        {
            var page = Element(classes, null);
            int at = lbPageBack != null && lbPageBack.parent == lobbyRoot ? lobbyRoot.IndexOf(lbPageBack) + 1 : 0;
            lobbyRoot.Insert(at, page);
            LobbyArt.Type(page);
            LobbyArt.Lean(page, 0);
            Show(page, false);
            return page;
        }

        void BuildShop()
        {
            if (lobbyRoot == null || shopPage != null) return;
            shopPage = CourtPage("lb-shop");
            shopStage = Element("court-display", shopPage);
            Place(shopStage, 71, 158, 655, 565);
            Element("court-base", shopStage);
            shopGear = Element("lb-img court-preview", shopStage);
            shopPage.RegisterCallback<DetachFromPanelEvent>(e => { if (e.target == shopPage) StopPerformance(); });
            for (int i = 0; i < 4; ++i)
            {
                int key = i + 1;
                var pick = Pressable("", "court-btn court-demo snd-toggle", shopPage, () => PickSlot(key));
                pick.name = "lb-perform-" + i;
                Place(pick, 84 + 159 * i, 640, 151, 76);
                Text("Ctrl + " + key, "court-demo-key", pick);
                slotNames.Add(Text("", "court-demo-name", pick));
                shopKeys.Add(pick);
                Show(pick, false);
            }
            shopUse = Text("", "court-use", shopPage);
            Place(shopUse, 84, 736, 412, 40);
            shopName = Text("", "court-name", shopPage);
            Place(shopName, 84, 768, 430, 73);
            LobbyArt.Lean(shopName, 14);
            shopName.RegisterCallback<GeometryChangedEvent>(_ => FitCourtLabel(shopName, D(399), 16, 34));
            shopAct = Pressable("", "court-btn face-minor snd-toggle", shopPage, () =>
            {
                if (CourtCloset.Kind(shopItem) == CourtInventory.Emote) StopPerformance();
                else shopCompare = !shopCompare;
                ShowTryOn();
            });
            shopAct.name = "lb-shop-act";
            Place(shopAct, 502, 763, 210, 60);
            CourtIcon("switch", shopAct, 22);
            shopActText = Text("", "court-act-label", shopAct);
            shopNevermind = Pressable(Loc.T("취소"), "court-btn court-nevermind face-minor snd-close", shopPage, CancelShopConfirm);
            shopNevermind.name = "lb-shop-cancel";
            Place(shopNevermind, 84, 855, 176, 80);
            shopPrimary = Pressable("", "court-btn face-primary snd-confirm", shopPage, PressShopPrimary);
            shopPrimary.name = "lb-shop-primary";
            shopPrimaryText = Text("", "court-primary", shopPrimary);
            shopHint = Text("", "court-hint", shopPage);
            Place(shopHint, 84, 937, 628, 33);

            shopKinds = Element("court-kinds", shopPage);
            for (int i = -1; i < CourtCloset.KindCount; i++)
            {
                int pick = i;
                var btn = Pressable(i < 0 ? Loc.T("전체") : CourtCloset.KindName(i), "court-btn court-kind snd-toggle", shopKinds,
                    () => { shopKind = pick; shopOffset = 0; shopItem = -1; CancelShopConfirm(); });
                btn.name = "lb-shop-kind-" + i;
                shopKindButtons.Add(btn);
            }
            var balance = Element("court-balance", shopPage);
            CourtIcon("crown-solid", balance, 25).style.unityBackgroundImageTintColor = LbMain;
            shopBalance = Text("", "court-funds", balance);
            shopMineBtn = Pressable("", "court-btn court-filter snd-toggle", shopPage, () =>
            {
                shopMine = !shopMine;
                shopOffset = 0;
                CancelShopConfirm();
            });
            shopMineBtn.name = "lb-shop-mine";
            shopMineBox = Element("court-box", shopMineBtn);
            CourtIcon("check", shopMineBox, 19);
            Text(Loc.T("보유만 보기"), "court-filter-text", shopMineBtn);
            shopShelf = Element("court-shelf", shopPage);
            Place(shopShelf, 786, 238, 1055, 711);
            shopPrev = Pressable("", "court-btn face-minor snd-toggle", shopPage, () => MoveShop(-1));
            shopNext = Pressable("", "court-btn face-minor snd-toggle", shopPage, () => MoveShop(1));
            shopPrev.name = "lb-shop-prev";
            shopNext.name = "lb-shop-next";
            CourtIcon("back", shopPrev, 21);
            CourtIcon("next", shopNext, 21);
            Place(shopPrev, 1196, 969, 56, 48);
            Place(shopNext, 1375, 969, 56, 48);
            shopNumbers = Text("", "court-page-number", shopPage);
            Place(shopNumbers, 1252, 969, 123, 48);
            shopDev = Text("", "court-test", shopPage);
            Place(shopDev, 80, 122, 632, 45);
        }

        void MoveShop(int direction)
        {
            int at = shopOffset + direction * PageSize;
            if (at < 0 || at >= stock.Count) return;
            shopOffset = at;
            shopItem = stock[at];
            shopKey = 0;
            CancelShopConfirm();
        }

        void PickSlot(int key)
        {
            if (Tab != LobbyTab.Shop || CourtCloset.Kind(shopItem) != CourtInventory.Emote || !CourtCloset.Owned(shopItem)) return;
            shopKey = key;
            CancelShopConfirm();
        }

        void ShowSlots(int item)
        {
            for (int i = 0; i < shopKeys.Count; ++i)
            {
                var key = shopKeys[i];
                bool live = CourtCloset.Kind(item) == CourtInventory.Emote;
                Show(key, live);
                if (!live) continue;
                key.SetEnabled(CourtCloset.Owned(item));
                int old = CourtCloset.Slot(item, i + 1);
                SetLabel(slotNames[i], old < 0 ? Loc.T("빈칸") : CourtCloset.Name(old));
                key.EnableInClassList("is-on", shopKey == i + 1);
                key.EnableInClassList("has-clip", old >= 0);
            }
        }

        public void TestCollection()
        {
            if (Tab != LobbyTab.Shop || !CourtCloset.TestingEnabled) return;
            CourtCloset.ToggleTest();
            shopKey = 0;
            CancelShopConfirm();
        }

        void CancelShopConfirm()
        {
            shopConfirming = false;
            shopBuyer = null;
            RefreshShop();
        }

        void ShowOwnedGoods()
        {
            if (ModeSelectOpen) CloseModeSelect(false);
            shopMine = true;
            shopKind = -1;
            SetTab(LobbyTab.Shop);
            CancelShopConfirm();
        }

        void PressShopPrimary()
        {
            int id = shopItem;
            if (Tab != LobbyTab.Shop || CourtInventory.Kind(id) < 0) return;
            CourtCloset.Refresh();
            if (CourtCloset.Owned(id))
            {
                if (CourtCloset.Kind(id) == CourtInventory.Emote)
                {
                    if (shopKey <= 0) return;
                    int next = CourtCloset.BoundTo(id) == shopKey ? 0 : shopKey;
                    if (CourtCloset.Assign(id, next))
                        ShowToast(next > 0 ? Loc.F("Ctrl + {0}에 설정했어요.", next) : Loc.T("단축키에서 해제했어요."), false);
                    shopKey = next;
                    CancelShopConfirm();
                    return;
                }
                if (CourtCloset.Wear(id))
                    ShowToast(Loc.F(CourtCloset.Worn(id) ? "{0} 장착 완료" : "{0} 장착 해제", CourtCloset.Name(id)), false);
                CancelShopConfirm();
                return;
            }
            int goal = CourtInventory.GoalFor(id);
            if (goal >= 0) { goalPicked = goal; SetTab(LobbyTab.Goals); return; }
            if (!shopConfirming || shopBuyer != MatchRecords.Owner)
            {
                shopBuyer = MatchRecords.Owner;
                shopConfirming = true;
                RefreshShop();
                return;
            }
            if (CourtCloset.Buy(id)) ShowToast(Loc.F("{0} 획득", CourtCloset.Name(id)), false);
            else ShowToast(Loc.T("왕관이 부족해요."), false);
            CancelShopConfirm();
        }

        void RefreshShop()
        {
            if (shopPage == null) return;
            CourtCloset.Refresh();
            shopDrawn = -1;
            DrawShop();
        }

        bool InStock(int item) => item >= 0 && (shopKind < 0 || CourtCloset.Kind(item) == shopKind) && (!shopMine || CourtCloset.Owned(item));

        void DrawShop()
        {
            shopDrawn = CourtCloset.Version;
            SetLabel(shopBalance, CourtCloset.Balance.ToString());
            for (int i = 0; i < shopKindButtons.Count; i++) shopKindButtons[i].EnableInClassList("is-on", i - 1 == shopKind);
            shopMineBtn.EnableInClassList("is-on", shopMine);
            foreach (var child in shopShelf.Children()) if (child is Button stale) actions.Remove(stale);
            shopShelf.Clear();
            stock.Clear();
            foreach (int item in CourtCloset.Order)
                if (InStock(item)) stock.Add(item);
            if (shopKind == CourtInventory.Emote) stock.Sort((x,y) => CourtInventory.Index(x).CompareTo(CourtInventory.Index(y)));
            bool any = stock.Count != 0;
            int selected = stock.IndexOf(shopItem);
            if (selected < 0)
            {
                shopItem = any ? stock[0] : -1;
                selected = 0;
                shopKey = 0;
                shopConfirming = false;
            }
            shopOffset = selected / PageSize * PageSize;
            for (int n = shopOffset; n < Mathf.Min(shopOffset + PageSize, stock.Count); ++n)
                ShopCard(stock[n], n - shopOffset);
            bool pages = stock.Count > PageSize;
            Show(shopPrev, pages); Show(shopNext, pages); Show(shopNumbers, pages);
            shopPrev.SetEnabled(shopOffset > 0);
            shopNext.SetEnabled(shopOffset + PageSize < stock.Count);
            SetLabel(shopNumbers, (shopOffset / PageSize + 1) + "  /  " + Mathf.CeilToInt(stock.Count / (float)PageSize));
            Show(shopDev, CourtCloset.InTest);
            SetLabel(shopDev, Loc.T("개발자 체험 중 · 전체 해금") + "     Ctrl + Shift + F10");
            if (!any) Text(Loc.T("보유한 아이템이 없어요."), "court-empty", shopShelf);
            Show(shopStage, any); Show(shopUse, any); Show(shopName, any); Show(shopAct, any); Show(shopPrimary, any);
            Show(shopHint, any);
            if (!any)
            {
                StopPerformance();
                foreach (var key in shopKeys) Show(key, false);
                Show(shopNevermind, false);
                return;
            }
            int id = shopItem;
            if (shopDrawnFor != id) { shopDrawnFor = id; shopCompare = false; shopKey = CourtCloset.BoundTo(id); }
            SetLabel(shopUse, CourtCloset.Use(id));
            string title = CourtCloset.Name(id);
            if (shopName.text != title)
            {
                SetLabel(shopName, title);
                shopName.style.fontSize = StyleKeyword.Null;
                // A new item can have a much longer name without changing the label's outer bounds.
                shopName.schedule.Execute(() => FitCourtLabel(shopName, D(399), 16, 34));
            }
            ShowTryOn();
            bool worn = CourtCloset.Worn(id), owned = CourtCloset.Owned(id);
            int goal = CourtInventory.GoalFor(id);
            bool shortfall = !owned && goal < 0 && CourtCloset.Balance < CourtInventory.Cost(id);
            bool confirm = shopConfirming && !owned && goal < 0 && !shortfall && shopBuyer == MatchRecords.Owner;
            shopConfirming = confirm;
            Show(shopNevermind, confirm);
            Place(shopPrimary, confirm ? 274 : 84, 855, confirm ? 438 : 628, 80);
            string words = worn ? Loc.T(id == 0 ? "장착 중" : "장착 해제") : owned ? Loc.T("장착하기")
                : goal >= 0 ? Loc.T("도전과제 보기") : Loc.T(confirm ? "구매 확인" : "구매하기") + "     " + CourtCloset.Price(id);
            bool clip = CourtCloset.Kind(id) == CourtInventory.Emote;
            bool clearing = clip && worn && CourtCloset.BoundTo(id) == shopKey;
            if (owned && clip) words = clearing ? Loc.T("장착 해제") :
                shopKey > 0 ? Loc.F("Ctrl + {0}에 설정", shopKey) : Loc.T("사용할 칸 선택");
            if (shopPrimaryText.text != words)
            {
                SetLabel(shopPrimaryText, words);
                shopPrimaryText.style.fontSize = StyleKeyword.Null;
                float limit = D(confirm ? 398 : 580);
                shopPrimaryText.schedule.Execute(() => FitCourtLabel(shopPrimaryText, limit, 13, 20));
            }
            SetLabel(shopHint, shortfall ? Loc.T("왕관이 부족해요.") : goal >= 0 && !owned ? Loc.T(goalTasks[goal])
                : confirm ? Loc.F("구매 후 남는 왕관 {0}개", CourtCloset.Balance - CourtInventory.Cost(id))
                : clip ? Loc.T(owned ? "위에서 단축키를 고른 다음 설정하세요." : "구매한 뒤 원하는 단축키에 설정하세요.")
                : CourtCloset.Kind(id) == CourtInventory.Ride ? (id == 5 ? Loc.T("물 위에서 이동 · R로 출발점 복귀") : Loc.T("W·S 전후진   A·D 조향   Shift 가속")) : "");
            shopPrimary.SetEnabled(!shortfall && !(worn && id == 0) && !(owned && clip && shopKey == 0));
            if (clip) worn = clearing;
            shopPrimary.EnableInClassList("face-primary", !worn);
            shopPrimary.EnableInClassList("face-minor", worn);
            shopPrimaryText.EnableInClassList("is-worn", worn);
        }

        void StopPerformance()
        {
            shopPlayer?.Dispose();
            shopPlayer = null;
            shopPlaying = -1;
        }
        void ShowTryOn()
        {
            bool clip = CourtCloset.Kind(shopItem) == CourtInventory.Emote;
            ShowSlots(shopItem);
            shopGear.style.bottom = clip ? D(85) : D(11);
            if (clip)
            {
                int native = CourtInventory.Native(shopItem) - 1;
                int mark = shopItem;
                if (shopPlaying != mark)
                {
                    StopPerformance();
                    shopPlaying = mark;
                    shopPlayer = CourtTheatre.Create?.Invoke(CourtInventory.Performer(shopItem), native);
                }
                SetLabel(shopActText, Loc.T("다시 보기"));
                if (shopPlayer?.Texture != null)
                {
                    shopGear.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(shopPlayer.Texture));
                    return;
                }
            }
            else
            {
                StopPerformance();
                SetLabel(shopActText, Loc.T(shopCompare ? "착용 모습 보기" : "기본 모습 보기"));
            }
            shopGear.style.backgroundImage = new StyleBackground(LobbyArt.Court(!clip && shopCompare ? "piece0" : CourtCloset.Picture(shopItem)));
        }

        void ShopCard(int id, int n)
        {
            var card = Pressable("", "court-btn court-card snd-toggle", shopShelf, () =>
            {
                shopItem = id;
                CancelShopConfirm();
            });
            card.name = "lb-shop-item-" + id;
            Place(card, n % 4 * 267.5f, n / 4 * 239.5f, 253, 225);
            bool on = id == shopItem;
            bool worn = CourtCloset.Worn(id), owned = CourtCloset.Owned(id);
            bool prize = CourtInventory.GoalFor(id) >= 0;
            card.EnableInClassList("is-on", on);
            var field = Element("court-field tone-" + (id % 6), card);
            Element("lb-img court-art", field).style.backgroundImage = new StyleBackground(LobbyArt.Court(CourtCloset.Picture(id)));
            if (CourtCloset.Kind(id) == CourtInventory.Emote)
            {
                var piece = Text(Loc.T(ChessPieces.Name(CourtInventory.Performer(id))), "court-actor", field);
                piece.pickingMode = PickingMode.Ignore;
            }
            Text(CourtCloset.Name(id), "court-item", card);
            var row = Element("court-caption", card);
            if (worn || !owned)
            {
                var icon = CourtIcon(worn ? "check" : prize ? "trophy" : "crown-solid", row, 19);
                icon.style.unityBackgroundImageTintColor = on ? LbDark : worn ? LbMint : LbMain;
            }
            var caption = Text(CourtCloset.BoundTo(id) > 0 ? "Ctrl + " + CourtCloset.BoundTo(id) : worn ? Loc.T("장착 중") : owned ? Loc.T("보유") : prize ? Loc.T("도전과제") : CourtCloset.Price(id), "court-state", row);
            caption.EnableInClassList("is-equipped", worn);
        }

        void TickShop()
        {
            if (shopPage == null || Tab != LobbyTab.Shop) return;
            if (!SideOpen && !ModeSelectOpen && !EmoteKeys.Blocked && EmoteKeys.CtrlHeld)
            {
                if (LegacyKeys.Down(KeyCode.F10) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))) TestCollection();
                else for (int k = 1; k <= 4; k++)
                    if (LegacyKeys.Down(KeyCode.Alpha0 + k) || LegacyKeys.Down(KeyCode.Keypad0 + k)) PickSlot(k);
            }
            if (shopDrawn != CourtCloset.Version) DrawShop();
            if (shopPlayer != null && shopPage.resolvedStyle.display != DisplayStyle.None) shopPlayer.Advance();
        }

        public void PreviewPerformance(int page, int index)
        {
            PreviewShop(CourtInventory.Show(page, index+1), false);
            shopKind = CourtInventory.Emote;
            shopKey = 0;
            RefreshShop();
        }

        public void PreviewShop(int item, bool confirm)
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            CloseSides();
            SetTab(LobbyTab.Shop);
            shopKind = -1; shopMine = false; shopDrawnFor = -1;
            shopItem = Mathf.Clamp(item, 0, CourtCloset.Count - 1);
            shopBuyer = MatchRecords.Owner;
            shopConfirming = confirm;
            RefreshShop();
        }
    }
}

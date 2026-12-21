using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129: 상점, the approved lobby's fifth tab (05_Claude_UI_Handoff 05_Shop, interactions.js shop()). Left, the fitting
    // room: the pawn using the item picked (a sword in hand, riding a ride, a spray beside it, an emote over it) on a lit
    // plinth, the item's use and name, its try-out (휘둘러 보기 / 달려 보기 / 뿌려 보기 / 표정 짓기) and one button:
    // 구매하기 → 취소 · 구매 확인, then 장착하기, then 장착 중. Right, the goods: 전체 and the four kinds, 보유만 보기, and the
    // shelf of cards (price, 보유, 장착 중). A click on a card only tries it on (미리보기); wearing it is the button's.
    // Everything sold here is LobbySample's: the mockup's examples, bought and worn for this run only, with no payment
    // and no grant (the rail says 시안용 가격 · 실제 결제 없음).
    public sealed partial class NetworkHudView
    {
        VisualElement shopPage, shopStage, shopGlow, shopPawn, shopGear, shopShelf, shopKinds, shopMineBox;
        Label shopUse, shopName, shopActText, shopPrimaryText;
        Button shopAct, shopPrimary, shopNevermind, shopMineBtn;
        SlantBox shopPrimaryShape;
        readonly List<Button> shopKindButtons = new List<Button>();
        readonly Dictionary<int, Texture2D> shopCardArt = new Dictionary<int, Texture2D>();
        bool shopConfirming, shopMine;
        int shopKind = -1, shopItem = 1, shopDrawn = -1, shopDrawnFor = -1;
        float shopActAt = -1f;
        const float ShopActSeconds = .7f;

        bool ShopConfirming => shopConfirming && Tab == LobbyTab.Shop;

        void CancelShopConfirm()
        {
            shopConfirming = false;
            RefreshShop();
        }

        // ---------- build ----------

        void BuildShop()
        {
            if (lobbyRoot == null || shopPage != null) return;
            shopPage = Element("lb-shop", null, PickingMode.Ignore);
            int at = lbPageBack != null && lbPageBack.parent == lobbyRoot ? lobbyRoot.IndexOf(lbPageBack) + 1 : 0;
            lobbyRoot.Insert(at, shopPage);

            // The fitting room.
            shopStage = Element("lb-shop-stage", shopPage);
            Place(shopStage, 77f, 140f, 708f, 580f);
            shopGlow = Element("lb-shop-glow", shopStage);
            shopGlow.style.backgroundImage = new StyleBackground(ShopGlowArt());
            Place(shopGlow, 20f, 10f, 640f, 560f);
            var plinth = Element("lb-shop-plinth", shopStage);
            plinth.style.backgroundImage = new StyleBackground(PlinthArt());
            Place(plinth, 63f, 445f, 540f, 116f);
            shopPawn = Element("lb-img lb-shop-pawn", shopStage);
            shopPawn.style.backgroundImage = new StyleBackground(LobbyArt.Get("piece0"));
            shopGear = Element("lb-img lb-shop-gear", shopStage);

            shopUse = Text("", "lb-shop-use", shopPage);
            Place(shopUse, 77f, 716f, 560f, 36f);
            shopName = Text("", "lb-shop-name", shopPage);
            Place(shopName, 77f, 748f, 540f, 70f);
            shopAct = Pressable("", "lb-shop-act snd-confirm", shopPage, PlayShopAct);
            shopAct.name = "lb-shop-try";
            Place(shopAct, 560f, 762f, 225f, 46f);
            Icon("replay", shopAct, D(27f));
            shopActText = Text("", "lb-shop-act-text", shopAct);

            shopPrimary = Pressable("", "lb-act lb-shop-buy snd-confirm", shopPage, PressShopPrimary);
            shopPrimary.name = "lb-shop-buy";
            shopPrimaryShape = new SlantBox(10f)
            {
                Fill = LbMain, Shadow = SlantBox.Hex(0xBA7413), ShadowOffset = new Vector2(0f, D(6.1f)),
                Checker = SlantBox.Hex(0x131528, .17f), CheckerCell = D(37f), CheckerSpan = D(116f),
            };
            shopPrimary.Add(shopPrimaryShape);
            var primaryRow = Element("lb-act-row", shopPrimary);
            shopPrimaryText = Text("", "lb-shop-buy-text", primaryRow);
            shopNevermind = Pressable(Loc.T("취소"), "lb-shop-nevermind snd-close", shopPage, CancelShopConfirm);
            shopNevermind.name = "lb-shop-nevermind";
            Place(shopNevermind, 77f, 840f, 210f, 100f);

            // The goods.
            shopKinds = Element("lb-shop-kinds", shopPage);
            Place(shopKinds, 870f, 168f, 987f, 64f);
            for (int kind = -1; kind < LobbySample.KindCount; kind++)
            {
                int k = kind;
                var button = Pressable(k < 0 ? Loc.T("전체") : LobbySample.KindName(k), "lb-shop-kind snd-tab", shopKinds, () => PickShopKind(k));
                shopKindButtons.Add(button);
            }
            Element("grow", shopKinds);
            shopMineBtn = Pressable("", "lb-shop-mine snd-toggle", shopKinds, () => { shopMine = !shopMine; RefreshShop(); });
            shopMineBtn.name = "lb-shop-mine";
            shopMineBox = Element("lb-shop-mine-box", shopMineBtn);
            Icon("ok", shopMineBox, D(22f));
            Text(Loc.T("보유만 보기"), "lb-shop-mine-text", shopMineBtn);

            shopShelf = Element("lb-shop-shelf", shopPage);
            Place(shopShelf, 870f, 256f, 988f, 686f);

            LobbyArt.Type(shopPage);
            LobbyArt.Lean(shopPage, 0);
            LobbyArt.Lean(shopPrimaryText, 9);
            Show(shopPage, false);
        }

        static void Place(VisualElement element, float x, float y, float w, float h)
        {
            element.style.position = Position.Absolute;
            element.style.left = D(x);
            element.style.top = D(y);
            element.style.width = D(w);
            element.style.height = D(h);
        }

        // ---------- picks ----------

        void PickShopKind(int kind)
        {
            shopKind = kind;
            shopConfirming = false;
            RefreshShop();
        }

        void PickShopItem(int item)
        {
            if (shopItem == item) return;
            shopItem = item;
            shopConfirming = false;
            shopActAt = -1f;
            RefreshShop();
        }

        // 내 프로필's 보유 아이템 보기: the shop with only what is owned.
        void ShowOwnedGoods()
        {
            if (ModeSelectOpen) CloseModeSelect(false);
            shopMine = true;
            shopKind = -1;
            shopConfirming = false;
            SetTab(LobbyTab.Shop);
            RefreshShop();
        }

        List<int> ShopStock()
        {
            var list = new List<int>();
            foreach (int item in LobbySample.Order)
                if ((shopKind < 0 || shopKind == LobbySample.Kind(item)) && (!shopMine || LobbySample.Owned(item))) list.Add(item);
            return list;
        }

        // 구매하기 → (구매 확인) → 장착하기 → 장착 중.
        void PressShopPrimary()
        {
            int item = shopItem;
            if (item < 0) return;
            if (LobbySample.Worn(item)) return;
            if (LobbySample.Owned(item)) { LobbySample.Wear(item); RefreshShop(); return; }
            if (!shopConfirming) { shopConfirming = true; RefreshShop(); return; }
            LobbySample.Buy(item);
            shopConfirming = false;
            ShowToast(Loc.F("{0} 구매 완료 · 시안용 동작이라 실제 결제와 지급은 없어요", LobbySample.Name(item)), false);
            RefreshShop();
        }

        void PlayShopAct()
        {
            shopActAt = Time.unscaledTime;
        }

        // ---------- refresh ----------

        void RefreshShop()
        {
            if (shopPage == null) return;
            shopDrawn = -1;
            DrawShop();
        }

        void DrawShop()
        {
            var list = ShopStock();
            if (list.Count > 0 && !list.Contains(shopItem)) { shopItem = list[0]; shopConfirming = false; }
            int stamp = LobbySample.Version * 1000 + (shopMine ? 500 : 0) + (shopKind + 1) * 50 + Mathf.Max(0, shopItem) + (shopConfirming ? 25 : 0);
            if (stamp == shopDrawn) return;
            shopDrawn = stamp;

            for (int i = 0; i < shopKindButtons.Count; i++) shopKindButtons[i].EnableInClassList("lb-shop-kind-on", i - 1 == shopKind);
            shopMineBtn.EnableInClassList("lb-shop-mine-on", shopMine);

            // The shelf.
            foreach (var child in shopShelf.Children()) if (child is Button stale) actions.Remove(stale);
            shopShelf.Clear();
            if (list.Count == 0) Text(Loc.T("보유한 아이템이 없어요."), "lb-shop-none", shopShelf);
            for (int n = 0; n < list.Count; n++) shopShelf.Add(ShopCard(list[n], n));

            // The fitting room.
            int item = shopItem;
            bool any = item >= 0 && list.Count > 0;
            Show(shopStage, any); Show(shopUse, any); Show(shopName, any); Show(shopAct, any); Show(shopPrimary, any);
            if (!any) { Show(shopNevermind, false); return; }
            int kind = LobbySample.Kind(item);
            SetLabel(shopUse, LobbySample.Use(item));
            SetLabel(shopName, LobbySample.Name(item));
            SetLabel(shopActText, kind == 0 ? Loc.T("휘둘러 보기") : kind == 1 ? Loc.T("달려 보기") : kind == 2 ? Loc.T("뿌려 보기") : Loc.T("표정 짓기"));
            shopGlow.style.unityBackgroundImageTintColor = LobbySample.Light(item);
            shopGear.style.backgroundImage = new StyleBackground(LobbyArt.Get(LobbySample.Picture(item)));
            if (shopDrawnFor != item) { shopDrawnFor = item; shopActAt = -1f; }
            PoseShop(item, 0f);

            bool worn = LobbySample.Worn(item), owned = LobbySample.Owned(item);
            Show(shopNevermind, shopConfirming && !owned);
            if (shopConfirming && !owned) Place(shopPrimary, 307f, 840f, 478f, 100f);
            else Place(shopPrimary, 77f, 840f, 708f, 100f);
            string words = worn ? "✓ " + Loc.T("장착 중") : owned ? Loc.T("장착하기")
                         : shopConfirming ? Loc.T("구매 확인") + "   " + LobbySample.Price(item)
                         : Loc.T("구매하기") + "   " + LobbySample.Price(item);
            SetLabel(shopPrimaryText, words);
            shopPrimary.EnableInClassList("lb-shop-settled", worn);
            var fill = worn ? SlantBox.Hex(0x2C3F6B) : LbMain;
            if (shopPrimaryShape.Fill != fill)
            {
                shopPrimaryShape.Fill = fill;
                shopPrimaryShape.Shadow = worn ? SlantBox.Hex(0x16213F) : SlantBox.Hex(0xBA7413);
                shopPrimaryShape.Checker = worn ? SlantBox.Hex(0xFFFFFF, .05f) : SlantBox.Hex(0x131528, .17f);
                shopPrimaryShape.Redraw();
            }
        }

        Button ShopCard(int item, int index)
        {
            bool on = item == shopItem;
            var card = Pressable("", "lb-shop-card snd-toggle", null, () => PickShopItem(item));
            card.name = "lb-shop-card-" + item;
            card.style.position = Position.Absolute;
            card.style.left = D(index % 4 * 251.9f);
            card.style.top = D(index / 4 * 235f);
            card.style.width = D(231.6f);
            card.style.height = D(213.5f);
            if (!shopCardArt.TryGetValue(item, out var art) || art == null)
            {
                var light = LobbySample.Light(item); var deep = LobbySample.Deep(item);
                art = MenuArt.Ramp(true, (0f, Color.Lerp(deep, light, .42f)), (.55f, Color.Lerp(deep, SlantBox.Hex(0x1B2550), .35f)),
                                   (1f, SlantBox.Hex(0x18203F)));
                shopCardArt[item] = art;
            }
            card.style.backgroundImage = new StyleBackground(art);
            card.EnableInClassList("lb-shop-card-on", on);
            var picture = Element("lb-img lb-shop-card-pic", card);
            picture.style.backgroundImage = new StyleBackground(LobbyArt.Get(LobbySample.Picture(item)));
            Text(LobbySample.Name(item), "lb-shop-card-name", card);
            bool worn = LobbySample.Worn(item), owned = LobbySample.Owned(item);
            var state = Element("lb-shop-card-state", card);
            if (worn) Icon("ok", state, D(22f)).AddToClassList("lb-shop-card-ok");
            var price = Text(worn ? Loc.T("장착 중") : owned ? Loc.T("보유") : LobbySample.Price(item), "lb-shop-card-price", state);
            price.EnableInClassList("lb-shop-card-have", owned && !worn);
            if (on)
            {
                // The picked card's folded yellow corner.
                var corner = new PolyMark(LbMain, 0f, 0f, 100f, 0f, 100f, 100f);
                corner.AddToClassList("lb-shop-corner");
                card.Add(corner);
            }
            return card;
        }

        // Where the pawn and the item stand for each kind, and the try-out's motion (t from 0 to 1, 0 at rest).
        void PoseShop(int item, float t)
        {
            int kind = LobbySample.Kind(item);
            float wave = t <= 0f || t >= 1f ? 0f : Mathf.Sin(t * Mathf.PI);
            shopPawn.style.rotate = new Rotate(0f);
            shopGear.style.rotate = new Rotate(0f);
            shopGear.style.scale = new Scale(Vector3.one);
            shopGear.style.opacity = 1f;
            shopPawn.style.translate = new Translate(0, 0);
            shopGear.style.translate = new Translate(0, 0);
            switch (kind)
            {
                case 0:   // the sword in the right hand; 휘둘러 보기 swings it down and back
                    Place(shopPawn, 60f, 85f, 430f, 430f);
                    Place(shopGear, 360f, 40f, 300f, 300f);
                    shopGear.style.transformOrigin = new TransformOrigin(Length.Percent(22f), Length.Percent(82f));
                    shopGear.style.rotate = new Rotate(-6f + 62f * wave);
                    shopPawn.style.rotate = new Rotate(4f * wave);
                    break;
                case 1:   // riding it; 달려 보기 runs it forward and back
                    Place(shopGear, 110f, 185f, 440f, 380f);
                    Place(shopPawn, 190f, 20f, 290f, 290f);
                    float run = D(70f) * Mathf.Sin(t * Mathf.PI * 2f) * (t > 0f && t < 1f ? 1f : 0f);
                    float bob = D(-14f) * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f));
                    shopGear.style.translate = new Translate(run, bob * .5f);
                    shopPawn.style.translate = new Translate(run, bob);
                    break;
                case 2:   // the spray beside it; 뿌려 보기 puffs it
                    Place(shopPawn, 40f, 85f, 430f, 430f);
                    Place(shopGear, 380f, 150f, 280f, 280f);
                    shopGear.style.scale = new Scale(Vector3.one * (1f + .22f * wave));
                    shopGear.style.opacity = 1f - .25f * wave;
                    break;
                default:  // the emote over its shoulder; 표정 짓기 pops it
                    Place(shopPawn, 40f, 95f, 420f, 420f);
                    Place(shopGear, 360f, 0f, 270f, 270f);
                    shopGear.style.transformOrigin = new TransformOrigin(Length.Percent(30f), Length.Percent(90f));
                    shopGear.style.scale = new Scale(Vector3.one * (t > 0f && t < 1f ? .55f + .55f * Mathf.Min(1f, t * 2.4f) - .1f * wave : 1f));
                    break;
            }
        }

        void TickShop()
        {
            if (shopPage == null || Tab != LobbyTab.Shop) return;
            DrawShop();
            if (shopActAt < 0f || shopItem < 0) return;
            float t = (Time.unscaledTime - shopActAt) / ShopActSeconds;
            if (t >= 1f) { shopActAt = -1f; t = 1f; }
            PoseShop(shopItem, t);
        }

        // ---------- art made here ----------

        static Texture2D shopGlowTexture, plinthTexture;

        // A soft round light (white; the item's light colour tints it).
        static Texture2D ShopGlowArt()
        {
            if (shopGlowTexture != null) return shopGlowTexture;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "lb-shop-glow" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * .38f * a * a));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return shopGlowTexture = texture;
        }

        // The fitting room's plinth: a pale blue disc seen from the side, two lit rims.
        static Texture2D PlinthArt()
        {
            if (plinthTexture != null) return plinthTexture;
            const int w = 540, h = 116;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "lb-shop-plinth" };
            var pixels = new Color32[w * h];
            var top = new Color(.34f, .47f, .74f, .62f);
            var rim = new Color(.66f, .78f, 1f, .85f);
            var side = new Color(.17f, .25f, .47f, .9f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Unity's rows go up from the bottom: the disc's face is the upper ellipse, its side the band under it.
                float px = (x + .5f) / w * 2f - 1f;
                float fy = (h - 1 - y + .5f);
                float faceY = (fy - 44f) / 44f;          // the face: an ellipse 88 px tall at the top
                float face = px * px + faceY * faceY;
                float sideBottom = (fy - 72f) / 44f;      // the side: the same ellipse 28 px lower
                float under = px * px + sideBottom * sideBottom;
                Color c = Color.clear;
                if (under <= 1f && fy > 44f) c = side;
                if (face <= 1f)
                {
                    c = top;
                    float inner = px * px / .72f + faceY * faceY / .72f;
                    if (face > .93f || Mathf.Abs(inner - 1f) < .035f) c = rim;
                }
                pixels[y * w + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return plinthTexture = texture;
        }

        // ---------- the capture tool's view ----------

        // LobbyTabsCapture: the shop with this item picked (and its purchase asked when `confirm`).
        public void PreviewShop(int item, bool confirm)
        {
            if (!lbOn) return;
            if (ModeSelectOpen) CloseModeSelect(false);
            CloseSides();
            SetTab(LobbyTab.Shop);
            shopKind = -1; shopMine = false;
            shopItem = Mathf.Clamp(item, 0, LobbySample.Count - 1);
            shopConfirming = confirm;
            RefreshShop();
        }
    }
}

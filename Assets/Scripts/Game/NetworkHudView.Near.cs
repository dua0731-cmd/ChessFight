using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 크게 보기 (R1135; the user 2026-12-23: "더블 클릭하면 각 칼 탈 것 등등 그 페이지마나 보일 수있게 할거야 기본으로360도 돌아가고 마우스로 회전 할 수 있게 또
    // 추가로 작업하면 좋을 것도 있으면 추가 해줘"): a thing of 꾸미기 on a page of its own, alone and big in the middle of a dark hall,
    // turning round and round (LobbyStage.Look.cs). A drag turns and tips it, the wheel comes nearer to what is under the pointer,
    // the right button moves the enlarged picture, a double click shows all of it again, Space stops and starts the turning. Its words
    // at the top left, the four keys and the one button of 꾸미기 under it (GoodPanel), so it is bought and put on here too; ‹ › and the
    // arrow keys go through what the page's shelf shows; a sword also in its piece's hand, a ride with its rider. Esc is back to the
    // page it was opened from, 꾸미기 or 도전과제.
    public sealed partial class NetworkHudView
    {
        VisualElement nearPage;
        GoodPanel nrPanel;
        Label nrState, nrCount, nrPurse, nrHeldText, nrStillText;
        MenuMarks.IconMark nrMark;
        VisualElement nrCoin;
        Button nrHeld, nrPrev, nrNext;
        bool nearOpen, nearHeld;
        LobbyTab nearFrom = LobbyTab.Dress;

        /// <summary>A thing of 꾸미기 is shown alone and big.</summary>
        public bool NearOpen => nearOpen;

        // The middle of the screen, over the button (and an emote's keys).
        Vector3 NearStand()
        {
            switch (CourtCloset.Kind(dressItem))
            {
                // the rook and the knight jump up to 2.6 m, the others 2.3
                case CourtInventory.Emote:
                    var actor = CourtInventory.Performer(dressItem);
                    return StandAt(640f, 470f, actor == PieceKind.Rook || actor == PieceKind.Knight ? 168f : 190f);
                // alone the horse and the duck are 2 m tall and the cannon cart 1.3 m
                case CourtInventory.Ride: return StandAt(640f, nearHeld ? 512f : 502f, nearHeld ? 198f : LobbyStage.RideTall(dressItem) > 1.6f ? 200f : 244f);
                case CourtInventory.Spray: return StandAt(640f, 510f, 248f);
                default: return StandAt(640f, nearHeld ? 522f : 536f, nearHeld ? 178f : 190f);
            }
        }

        void BuildNear()
        {
            nearPage = Element("lt-page nr-page", null);
            lobbyRoot.Insert(lobbyRoot.IndexOf(dressPage) + 1, nearPage);
            nearPage.style.display = DisplayStyle.None;
            var stage = Element("nr-stage", nearPage, PickingMode.Position);
            Handled(stage);

            nrPanel = PanelOf(nearPage);
            KeepIn(nrPanel.Name, 500f, 48f, 26f);   // clear of what stands in the middle
            var state = Element("row nr-state", nearPage);
            nrMark = new MenuMarks.IconMark(MenuMarks.Icon.Check, 2.6f);
            nrMark.AddToClassList("nr-mark");
            state.Add(nrMark);
            nrCoin = Element("nr-coin", state);
            nrCoin.Add(new MenuMarks.CrownMark(PieceFigure.Hex(0xF0C766), Color.clear, 0f));
            nrState = Text("", "nr-state-text", state);

            nrHeld = Pressable("", "fb fb-wood fb-sm nr-held", nearPage, () => { nearHeld = !nearHeld; RefreshNear(); SetStage(); });
            nrHeldText = Text("", "fb-text", nrHeld);
            AddIcon(nrHeld, MenuMarks.Icon.Swap);
            nrPrev = Pressable("", "fb fb-dark nr-step nr-prev", nearPage, () => StepNear(-1));
            nrPrev.Add(Arrow(-1f));
            nrNext = Pressable("", "fb fb-dark nr-step nr-next", nearPage, () => StepNear(1));
            nrNext.Add(Arrow(1f));
            nrCount = Text("", "nr-count", nearPage);

            var purse = Element("row nr-purse", nearPage);
            Element("nr-purse-crown", purse).Add(new MenuMarks.CrownMark(PieceFigure.Hex(0xF0C766), Color.clear, 0f));
            nrPurse = Text("", "nr-purse-count", purse);

            var keys = Element("row nr-keys", nearPage);
            Key("드래그", "회전");
            Key("휠", "확대");
            nrStillText = Key("Space", "멈춤");
            Key("← →", "다른 아이템");

            var back = Pressable("", "fb fb-wood fb-sm ms-back lt-back", nearPage, CloseNear);
            back.name = "lt-back";
            Text(Loc.T("돌아가기"), "fb-text", back);
            Text("Esc", "a-cap fb-cap", back);
            AddIcon(back, MenuMarks.Icon.Back);

            Label Key(string cap, string does)
            {
                Text(Loc.T(cap), "a-cap nr-cap", keys);
                return Text(Loc.T(does), "nr-does", keys);
            }

        }

        // An arrow to the right (1) or to the left (-1).
        static MenuMarks.IconMark Arrow(float way)
        {
            var mark = new MenuMarks.IconMark(MenuMarks.Icon.Next, 2.4f);
            mark.AddToClassList("nr-arrow");
            mark.style.scale = new Scale(new Vector3(way, 1f, 1f));
            return mark;
        }

        // What the pointer does to the thing itself: anywhere on the page but its buttons.
        void Handled(VisualElement area)
        {
            int held = -1;   // the button that holds it: 0 turns, 1 or 2 moves the picture
            Vector2 last = default;
            area.RegisterCallback<PointerDownEvent>(e =>
            {
                var stage = LobbyStage.Current;
                if (stage == null || held >= 0) return;
                if (e.button == 0 && e.clickCount == 2) { stage.RestGood(); NearZoomed(); return; }
                held = e.button;
                last = e.position;
                area.CapturePointer(e.pointerId);
                if (held == 0) stage.HoldGood(true);
            });
            area.RegisterCallback<PointerMoveEvent>(e =>
            {
                var stage = LobbyStage.Current;
                if (stage == null || held < 0) return;
                // Both buttons down, the one that holds it let go first: UI Toolkit tells that as a move.
                if ((e.pressedButtons & (1 << held)) == 0) { LetGo(e.pointerId); return; }
                Vector2 by = (Vector2)e.position - last;
                last = e.position;
                if (held == 0) stage.DragGood(by / Mathf.Max(.2f, pageScale));
                else stage.PanGood(new Vector2(by.x / Mathf.Max(1f, lobbyRoot.resolvedStyle.width), -by.y / Mathf.Max(1f, lobbyRoot.resolvedStyle.height)));
            });
            area.RegisterCallback<PointerUpEvent>(e => LetGo(e.pointerId));   // no button is down any more
            area.RegisterCallback<PointerCaptureOutEvent>(e => LetGo(e.pointerId));
            area.RegisterCallback<WheelEvent>(e =>
            {
                float w = lobbyRoot.resolvedStyle.width, h = lobbyRoot.resolvedStyle.height;
                if (w > 0f && h > 0f && Mathf.Abs(e.delta.y) > 0f)
                    LobbyStage.Current?.ZoomGood(e.delta.y < 0f ? 1f : -1f, new Vector2(e.mousePosition.x / w, 1f - e.mousePosition.y / h));
                NearZoomed();
                e.StopPropagation();
            });

            void LetGo(int pointer)
            {
                if (held == 0) LobbyStage.Current?.HoldGood(false);
                held = -1;
                if (area.HasPointerCapture(pointer)) area.ReleasePointer(pointer);
            }
        }

        /// <summary>The picked thing of 꾸미기 alone and big.</summary>
        public void OpenNear()
        {
            if (nearOpen || Tab != LobbyTab.Dress) return;
            nearFrom = LobbyTab.Dress;
            nearOpen = true;
            nearHeld = false;
            MenuSound.Play(MenuSound.Kind.Open);
            ShowNear(true);
        }

        /// <summary>Back to the page it was opened from.</summary>
        public void CloseNear()
        {
            if (!nearOpen) return;
            nearOpen = false;
            dressConfirm = false;
            ShowNear(false);
            if (nearFrom != LobbyTab.Dress && Tab == LobbyTab.Dress) SetTab(nearFrom);
        }

        /// <summary>For the capture tool: 꾸미기 with that thing picked, or on 크게 보기 (1: alone, 2: in the hand, ridden).</summary>
        public void PreviewDress(int item, int near = 0)
        {
            CloseNear();
            OpenDressOn(item);
            if (near == 0) return;
            OpenNear();
            nearHeld = near == 2;
            RefreshNear();
            SetStage();
        }

        void ShowNear(bool on)
        {
            Turned();
            lobbyRoot.EnableInClassList("near-open", on);
            Show(nearPage, on);
            Show(dressPage, !on && Tab == LobbyTab.Dress);
            if (on) CloseVoiceMenu();
            Enter(on ? nearPage : dressPage);
            if (Tab != LobbyTab.Dress) return;
            RefreshDress();
            SetStage();
        }

        // The one before or after on the shelf, round and round; the page turns with it.
        void StepNear(int by)
        {
            if (dsShown.Count == 0) return;
            int at = dsShown.IndexOf(dressItem), to = at < 0 ? 0 : (at + by + dsShown.Count) % dsShown.Count;
            dressPageAt = to / GoodsPerPage;
            PickGood(dsShown[to]);
        }

        void NearKeys()
        {
            if (EnterDown)
            {
                if (!Usable(nrPanel.Main)) return;
                MenuSound.Play(MenuSound.Kind.Confirm);
                PressDress();
                return;
            }
            if (LegacyKeys.Down(KeyCode.Space) && LobbyStage.Current != null)
            {
                LobbyStage.Current.GoodStill = !LobbyStage.Current.GoodStill;
                MenuSound.Play(MenuSound.Kind.Toggle);
                NearStill();
                return;
            }
            int by = LegacyKeys.Down(KeyCode.RightArrow) ? 1 : LegacyKeys.Down(KeyCode.LeftArrow) ? -1 : 0;
            if (by == 0) return;
            MenuSound.Play(MenuSound.Kind.Piece);
            StepNear(by);
        }

        // Enlarged it lies under the words over the button, so they go.
        void NearZoomed() => nearPage.EnableInClassList("nr-close", LobbyStage.Current != null && LobbyStage.Current.GoodZoom > 1.05f);

        void NearStill() => nrStillText.text = LobbyStage.Current != null && LobbyStage.Current.GoodStill ? Loc.T("돌리기") : Loc.T("멈춤");

        void RefreshNear()
        {
            FillPanel(nrPanel);
            int item = dressItem, kind = CourtCloset.Kind(item);
            bool owned = CourtCloset.Owned(item), worn = owned && CourtCloset.Worn(item), goal = !owned && CourtInventory.GoalFor(item) >= 0;
            nrState.text = StateOf(item);
            Show(nrMark, worn || goal);
            nrMark.Set(worn ? MenuMarks.Icon.Check : MenuMarks.Icon.Trophy);
            Show(nrCoin, !owned && !goal);
            nrState.parent.EnableInClassList("nr-worn", worn);
            nrPurse.text = CourtCloset.Balance.ToString();
            bool ride = kind == CourtInventory.Ride;
            Show(nrHeld, ride || kind == CourtInventory.Blade);
            nrHeldText.text = nearHeld ? ride ? Loc.T("탈것만 보기") : Loc.T("칼만 보기") : ride ? Loc.T("탄 모습 보기") : Loc.T("손에 든 모습 보기");
            nrCount.text = dsShown.IndexOf(item) + 1 + " / " + dsShown.Count;
            Show(nrCount, dsShown.Contains(item));
            Enable(nrPrev, dsShown.Count > 1);
            Enable(nrNext, dsShown.Count > 1);
            NearStill();
        }
    }
}

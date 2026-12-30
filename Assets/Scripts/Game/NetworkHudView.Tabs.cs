using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // What the lobby shows: 로비 (the party, the mode, the start), 기물 도감, 전적, 순위 - a page of 전적's since R1135 (R743 to
    // then a tab of its own) - 도전과제 and 꾸미기 (R1135): the top bar has all but 순위.
    public enum LobbyTab { Play, Codex, Record, Rank, Goals, Dress }

    // R736 (user 11-21: "도감 A + 전적 A", the mock-up https://claude.ai/artifact/37oLnyQwLavWDdPo5x2ScH): the top bar's
    // 기물 도감 and 전적 open pages over the lobby in place of the play HUD (Docs/Architecture/UI.md §3-1).
    //  - 기물 도감: NetworkHudView.Codex.cs; 도전과제: NetworkHudView.Goals.cs; 꾸미기: NetworkHudView.Dress.cs (R1135).
    //  - 전적 (R1135, JY's layout): the piece played most on a round stand on the left (LobbyStage.Showcase) over the rate,
    //    the last ten matches and a mode's own numbers; on the right the recent matches, five a page, a press on one for its
    //    detail (MatchRecords, Core RecordBook and RecordGlance). The list's filter is the left's too. 내 전적 / 순위 at the
    //    top left turns the page to the Steam leaderboards (NetworkHudView.Ranking.cs).
    // Built in code over NetworkHud.uxml's tabs (tab-play, tab-codex, ...); the play HUD (class play-only) is
    // hidden by visibility while another tab is up, so Render's own show / hide of it never fights this.
    public sealed partial class NetworkHudView
    {
        public LobbyTab Tab { get; private set; } = LobbyTab.Play;
        // The piece the 3D stage shows for the page that is up, if any.
        public PieceKind? StagePiece => Tab == LobbyTab.Codex ? CodexKind : Tab == LobbyTab.Record ? recordPiece : (PieceKind?)null;

        // What stands on the stage for the page that is up: the party for 로비, else on the page's stand a piece (기물 도감, 전적) or
        // one of 꾸미기's things (도전과제 its prize).
        void SetStage()
        {
            var stage = LobbyStage.Current;
            if (stage == null) return;
            stage.Shop = Tab == LobbyTab.Dress;
            switch (Tab)
            {
                case LobbyTab.Codex: stage.Showcase(true, CodexKind, codexTeam, CodexStand, true, codexMode == 1, CourtInventory.SwordOf(CourtCloset.Look, CodexKind)); break;
                case LobbyTab.Record: stage.Showcase(true, recordPiece, 0, RecordStand); break;
                case LobbyTab.Goals: stage.ShowGood(CourtInventory.Prize(goalPicked), false, GoalStand); break;
                case LobbyTab.Dress: stage.ShowGood(dressItem, dressPlain, nearOpen ? NearStand : DressStand, nearOpen, !nearOpen || nearHeld); NearZoomed(); break;
                default: stage.Showcase(Tab != LobbyTab.Play || ModeSelectOpen, null, 0); break;
            }
        }

        // A place of a page (its 1280 x 720) as LobbyStage takes it: where the feet are, a fraction of the screen from the bottom
        // left, and the share of the screen's height a metre takes there (`metre`: in the page's pixels), so what stands there
        // stays as big as the page is drawn whatever the window's shape.
        Vector3 StandAt(float x, float y, float metre)
        {
            float w = lobbyRoot != null ? lobbyRoot.resolvedStyle.width : 0f, h = lobbyRoot != null ? lobbyRoot.resolvedStyle.height : 0f;
            if (float.IsNaN(w) || w <= 0f || float.IsNaN(h) || h <= 0f) { w = PageWidth; h = PageHeight; }
            return new Vector3((pageAt.x + x * pageScale) / w, 1f - (pageAt.y + y * pageScale) / h, metre * pageScale / h);
        }

        // 전적's piece: over the middle of the card with its numbers (.rc-card).
        Vector3 RecordStand() => StandAt(228f, 428f, 128f);

        // A drag across `area` turns what stands on the stage; its front follows the pointer (R738, the user 11-21: "왼쪽으로
        // 마우스로 돌리면 화면에서 왼쪽으로 돌아야 하는데 반대가 됐어").
        // R1135 ⑤: a press let go where it was put down is a click (`clicked`), not a turn. `turned` is asked first with how far the
        // pointer went: true, and the drag was its own.
        const float ClickSlack = 6f;

        static void Turnable(VisualElement area, Action clicked = null, Func<Vector2, bool> turned = null)
        {
            bool turning = false, moved = false;
            Vector2 from = default, at = default;
            area.RegisterCallback<PointerDownEvent>(e =>
            {
                turning = true;
                moved = false;
                from = at = e.position;
                area.CapturePointer(e.pointerId);
            });
            area.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!turning) return;
                if (((Vector2)e.position - at).magnitude > ClickSlack) moved = true;
                if (!moved && clicked != null) return;
                Vector2 by = (Vector2)e.position - from;
                from = e.position;
                if (turned != null && turned(by)) return;
                if (Mathf.Abs(by.x) > 0f && LobbyStage.Current != null) LobbyStage.Current.SpinShowcase(-by.x * .6f);
            });
            area.RegisterCallback<PointerUpEvent>(e =>
            {
                bool click = turning && !moved && e.button == 0;
                turning = false;
                if (area.HasPointerCapture(e.pointerId)) area.ReleasePointer(e.pointerId);
                if (click) clicked?.Invoke();
            });
            area.RegisterCallback<PointerCaptureOutEvent>(_ => turning = false);
        }

        // 돌아가기 at a page's bottom left, as on the mode screen.
        Button BackButton(VisualElement page, Action does = null)
        {
            var back = Pressable("", "fb fb-wood fb-sm ms-back lt-back", page, does ?? (() => SetTab(LobbyTab.Play)));
            back.name = "lt-back";
            Text(Loc.T("돌아가기"), "fb-text", back);
            AddIcon(back, MenuMarks.Icon.Back);
            return back;
        }

        // Several picks in one frame, one of them on (.pg-seg).
        static void Lit(Button pick, bool on) => pick?.EnableInClassList("pg-on", on);

        // The pages are laid out for the 1280 x 720 panel a 16:9 window gives. A wider window (21:9) gives less height, a bigger
        // 메뉴 크기 less of both: the page is then drawn smaller as a whole, in the middle under the top bar, not cut off (R1135).
        // A taller window (16:10, 4:3) or a smaller 메뉴 크기 gives more: the page stays as it is, in the middle and a little high.
        const float PageWidth = 1280f, PageHeight = 720f, BarHeight = 48f;
        float pageScale = 1f;
        Vector2 pageAt;

        void FitPages()
        {
            float w = lobbyRoot.resolvedStyle.width, h = lobbyRoot.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0f || float.IsNaN(h) || h <= 0f) return;
            float fit = Mathf.Min(w / PageWidth, (h - BarHeight) / (PageHeight - BarHeight));
            pageScale = fit < .999f ? Mathf.Max(.2f, fit) : 1f;
            float spare = Mathf.Max(0f, h - BarHeight - (PageHeight - BarHeight) * pageScale);
            pageAt = new Vector2((w - PageWidth * pageScale) / 2f, BarHeight * (1f - pageScale) + spare * .4f);
            bool whole = pageScale >= 1f && pageAt.sqrMagnitude < 4f;
            if (whole) pageAt = Vector2.zero;
            lobbyRoot.EnableInClassList("lobby-narrow", w < 1200f);
            foreach (var page in new[] { codexPage, recordPage, rankPage, recordFrame, goalsPage, dressPage, nearPage })
            {
                var s = page.style;
                if (whole)
                {
                    s.left = s.top = s.right = s.bottom = s.width = s.height = StyleKeyword.Null;
                    s.transformOrigin = StyleKeyword.Null;
                    s.scale = StyleKeyword.Null;
                    continue;
                }
                s.left = pageAt.x;
                s.top = pageAt.y;
                s.right = s.bottom = StyleKeyword.Auto;
                s.width = PageWidth;
                s.height = PageHeight;
                s.transformOrigin = new TransformOrigin(0f, 0f);
                s.scale = new Scale(new Vector3(pageScale, pageScale, 1f));
            }
            // The mode screen's cards (.ms-centre: 374 high at 167, its title 60 over it) between the top bar and the bottom row.
            var centre = root.Q(className: "ms-centre");
            if (centre == null) return;
            float size = Mathf.Clamp((h - 152f) / 434f, .2f, 1f);
            centre.style.top = Mathf.Min(167f, h - 80f - 374f * size) + Mathf.Max(0f, h - PageHeight) * .4f;
            centre.style.transformOrigin = new TransformOrigin(Length.Percent(50f), 0f);
            centre.style.scale = new Scale(new Vector3(size, size, 1f));
        }

        const int RowsPerPage = 5, PageNumbers = 5;
        readonly Dictionary<LobbyTab, Button> tabButtons = new Dictionary<LobbyTab, Button>();
        Label tabClock;
        VisualElement lobbyRoot, pageShade, codexPage, recordPage;
        // Over 전적 and its 순위: 내 전적 / 순위 at the top left, 돌아가기 at the bottom left.
        VisualElement recordFrame, recordShade;
        Button recordMine, recordRank;

        // ---------- record widgets ----------
        PieceKind recordPiece = PieceKind.Pawn;
        Label rcMost, rcRateCap, rcRate, rcTotals, rcLastCap, rcLast, rcEmpty, rcEmptySub;
        Button rcEmptyGo;   // R1135: from an empty list straight to the mode screen
        VisualElement rcStats;
        readonly VisualElement[] rcTicks = new VisualElement[RecordGlance.Strip];
        readonly Label[] rcStat = new Label[3], rcStatCap = new Label[3];
        readonly Button[] rcFilters = new Button[4], rcNumbers = new Button[PageNumbers];
        VisualElement rcPager;
        Button rcPrev, rcNext;
        int recordFilter, recordPageAt;   // filter: 0 every mode, 1 Pawn Rush, 2 Sword Fight, 3 rooms players made (R1052)
        sealed class RecordRow
        {
            public Button Root;
            public VisualElement Dot, Icon;
            public Label Result, Mode, Piece, Main, Sub, Size, When, Ranked;
        }
        readonly List<RecordRow> rcRows = new List<RecordRow>();
        // R742: the record on each row of the page shown (a press on it opens its detail).
        readonly List<MatchRecord> rcShown = new List<MatchRecord>();

        static readonly string[] FilterModes = { null, GameModes.KingRush.Key, GameModes.SwordFight.Key };

        void BuildTabs()
        {
            lobbyRoot = root.Q(className: "lobby") ?? root;
            Tabbed(LobbyTab.Play, "tab-play");
            Tabbed(LobbyTab.Codex, "tab-codex");
            Tabbed(LobbyTab.Record, "tab-record");
            Tabbed(LobbyTab.Goals, "tab-goals");
            Tabbed(LobbyTab.Dress, "tab-dress");
            // Matching goes on while another page is up: its time under 로비, where 매칭 취소 is.
            tabClock = Text("", "a-tab-clock", root.Q("tab-play")?.parent);
            // What only the play tab shows.
            root.Q("lineup")?.AddToClassList("play-only");   // (R1009: the mode rail that was here is gone)
            root.Q(className: "bottom-right")?.AddToClassList("play-only");

            // The pages go under the top bar and every window (they come after in the tree), over the lineup's layer.
            var lineup = root.Q("lineup");
            int at = lineup != null && lineup.parent == lobbyRoot ? lobbyRoot.IndexOf(lineup) : 0;
            pageShade = Element("lt-shade", null);
            codexPage = Element("lt-page", null);
            recordPage = Element("lt-page", null);
            rankPage = Element("lt-page", null);
            recordFrame = Element("lt-page", null);
            goalsPage = Element("lt-page", null);
            dressPage = Element("lt-page", null);
            lobbyRoot.Insert(at, dressPage);
            lobbyRoot.Insert(at, goalsPage);
            lobbyRoot.Insert(at, recordFrame);
            lobbyRoot.Insert(at, rankPage);
            lobbyRoot.Insert(at, recordPage);
            lobbyRoot.Insert(at, codexPage);
            lobbyRoot.Insert(at, pageShade);
            BuildCodex();
            BuildRecord();
            BuildRanking();
            BuildRecordFrame();
            BuildGoals();
            BuildDress();
            lobbyRoot.RegisterCallback<GeometryChangedEvent>(_ => FitPages());
            foreach (var page in new[] { pageShade, codexPage, recordPage, rankPage, recordFrame, goalsPage, dressPage }) page.style.display = DisplayStyle.None;
            MatchRecords.Changed += OnRecordsChanged;
            Rankings.Changed += OnRankingsChanged;
            // R1237: the controller's LB and RB turn the pages.
            tabButtons.TryGetValue(TabOrder[0], out var first);
            PadFocus.Tabs(first?.parent?.parent, TurnTab);
        }

        static readonly LobbyTab[] TabOrder = { LobbyTab.Play, LobbyTab.Codex, LobbyTab.Goals, LobbyTab.Record, LobbyTab.Dress };

        void TurnTab(int by)
        {
            int at = System.Array.IndexOf(TabOrder, Tab == LobbyTab.Rank ? LobbyTab.Record : Tab);
            for (int i = 1; i < TabOrder.Length; i++)
            {
                var tab = TabOrder[((at + by * i) % TabOrder.Length + TabOrder.Length) % TabOrder.Length];
                if (!tabButtons.TryGetValue(tab, out var button) || !Usable(button)) continue;
                MenuSound.Play(MenuSound.Kind.Tab);
                if (tab == LobbyTab.Play) CloseModeSelect(false);
                SetTab(tab);
                return;
            }
        }

        // R1237: what a drag and the wheel do to the thing on show, by the right stick, LT and RT.
        const float PadTurn = 420f, PadZoom = 5f;   // the page's pixels a second; wheel notches a second
        bool padHolds;

        // B held on a screen that shows 매칭 취소 is that button (GamePad.HeldToCancel), which fills meanwhile. Not under a card or a window.
        bool padCancels;
        void PadCancel(bool covered)
        {
            var on = ModeSelectOpen ? msCancel : Tab == LobbyTab.Play ? cancel : null;
            bool can = padCancels && !covered && Usable(on) && guideTour == GuideTour.None && !nearOpen && voiceMenuIndex < 0 && !SettingsWindow.IsOpen
                       && !ChatBox.KeysHeld && !Visible(codeModal) && !Visible(friendsPanel) && !Visible(partyPanel);
            float share = 0f;
            bool done = can && GamePad.HeldToCancel(out share);
            WalnutPlate.Fill(cancel, on == cancel && !done ? share : 0f);
            WalnutPlate.Fill(msCancel, on == msCancel && !done ? share : 0f);
            if (!done) return;
            WalnutPlate.Pulse(on);
            MenuSound.Play(MenuSound.Kind.Close);
            Cancel?.Invoke();
        }

        void PadTurns()
        {
            var stage = LobbyStage.Current;
            Vector2 stick = stage != null && Tab != LobbyTab.Play && !ModeSelectOpen && !SettingsWindow.IsOpen ? GamePad.MenuStick : Vector2.zero;
            if (nearOpen)
            {
                bool holds = stick.sqrMagnitude > .01f;
                if (holds != padHolds) stage?.HoldGood(padHolds = holds);
                if (holds) stage.DragGood(new Vector2(stick.x, -stick.y) * (PadTurn * Time.unscaledDeltaTime));
                float nearer = (GamePad.MenuHeld(GamePad.RT) ? 1f : 0f) - (GamePad.MenuHeld(GamePad.LT) ? 1f : 0f);
                if (nearer != 0f && stage != null)
                {
                    stage.ZoomGood(nearer * PadZoom * Time.unscaledDeltaTime, new Vector2(.5f, .5f));
                    NearZoomed();
                }
                return;
            }
            padHolds = false;
            // (up and down is a list's)
            if (Mathf.Abs(stick.x) < .15f || Mathf.Abs(stick.x) < Mathf.Abs(stick.y)) return;
            var by = new Vector2(stick.x * PadTurn * Time.unscaledDeltaTime, 0f);
            if (Tab == LobbyTab.Codex && TurnShow(by)) return;
            stage.SpinShowcase(-by.x * .6f);
        }

        void Tabbed(LobbyTab tab, string name)
        {
            // R1135: the top bar stays over the mode screen, so 로비 pressed there is the way back to the lobby.
            var button = Bind(root, name, () => { if (tab == LobbyTab.Play) CloseModeSelect(false); SetTab(tab); });
            if (button != null) tabButtons[tab] = button;
        }

        void OnRecordsChanged()
        {
            if (Tab == LobbyTab.Record) RefreshRecord();
            if (Tab == LobbyTab.Rank) RefreshRanking();
            if (Tab == LobbyTab.Goals) RefreshGoals();
            if (Tab == LobbyTab.Dress) RefreshDress();
        }

        // 내 전적 / 순위 and 돌아가기 (R1135): the lobby's own buttons (.ms-pick, .fb-wood), over both pages.
        void BuildRecordFrame()
        {
            var pick = Element("pg-seg lt-switch", recordFrame);
            recordMine = Pressable(Loc.T("내 전적"), "pg-pick lt-switch-btn", pick, () => SetTab(LobbyTab.Record));
            recordMine.name = "lt-mine";
            recordRank = Pressable(Loc.T("순위"), "pg-pick lt-switch-btn", pick, () => SetTab(LobbyTab.Rank));
            recordRank.name = "lt-rank";
            Show(pick, SteamEdition.Leaderboards);   // R1226: no 순위 in the Steam submission, so nothing to turn to
            // Over a match's detail it goes back to the list, as Esc does.
            recordBack = BackButton(recordFrame, () => { if (RecordDetailOpen) CloseRecordDetail(); else SetTab(LobbyTab.Play); }).Q<Label>(className: "fb-text");
        }

        // Shows a tab: its page, its rule under the name, the 3D stage's showcase (through TabChanged).
        public void SetTab(LobbyTab tab, bool force = false)
        {
            if (Tab == tab && !force) return;
            Turned();
            bool frame = Tab == LobbyTab.Record || Tab == LobbyTab.Rank;
            Tab = tab;
            if (nearOpen && tab != LobbyTab.Dress) { nearOpen = false; ShowNear(false); }
            if (tab != LobbyTab.Codex) CloseShow();   // R1135 ⑤: the skill shown there goes with its page
            bool away = tab != LobbyTab.Play;   // the mode screen is shut before 로비 comes back
            lobbyRoot?.EnableInClassList("tab-away", away);
            Show(pageShade, tab == LobbyTab.Record || tab == LobbyTab.Rank);
            Show(codexPage, tab == LobbyTab.Codex);
            Show(recordPage, tab == LobbyTab.Record);
            Show(rankPage, tab == LobbyTab.Rank);
            Show(goalsPage, tab == LobbyTab.Goals);
            Show(dressPage, tab == LobbyTab.Dress && !nearOpen);
            Show(recordFrame, tab == LobbyTab.Record || tab == LobbyTab.Rank);
            // R1135: a page rises into its place (not the frame 전적 and 순위 share, from one of them to the other)
            if (!force) Enter(tab == LobbyTab.Codex ? codexPage : tab == LobbyTab.Record ? recordPage : tab == LobbyTab.Rank ? rankPage : tab == LobbyTab.Goals ? goalsPage : tab == LobbyTab.Dress ? dressPage : null);
            if (!force && !frame && (tab == LobbyTab.Record || tab == LobbyTab.Rank)) Enter(recordFrame);
            pageShade?.EnableInClassList("lt-shade-record", tab == LobbyTab.Record);
            Show(recordShade, tab == LobbyTab.Record);
            Lit(recordMine, tab == LobbyTab.Record);
            Lit(recordRank, tab == LobbyTab.Rank);
            foreach (var pair in tabButtons)
            {
                bool on = pair.Key == tab || (pair.Key == LobbyTab.Record && tab == LobbyTab.Rank);
                pair.Value.EnableInClassList("a-tab-on", on);
                pair.Value.parent?.EnableInClassList("a-tab-lit", on);
            }
            if (away)
            {
                CloseModeSelect(false);   // R1009
                CloseVoiceMenu();
                Close(partyPanel);
                Close(friendsPanel);
            }
            if (tab == LobbyTab.Codex) RefreshCodex();
            CloseRecordDetail();   // R742: a tab always opens on its own first view
            ShowRules(false);
            if (tab == LobbyTab.Record) { recordPageAt = 0; RefreshRecord(); }
            if (tab == LobbyTab.Rank) OpenRanking();
            if (tab == LobbyTab.Goals) { CourtCloset.SeenNews(); RefreshGoals(); }   // R1142: the dot by its name
            if (tab == LobbyTab.Dress) OpenDress();
            SetStage();
        }

        // The keys of the page that is up.
        void PageKeys()
        {
            if (Tab == LobbyTab.Codex) CodexKeys();
            else if (Tab == LobbyTab.Record) RecordKeys();
            else if (Tab == LobbyTab.Rank) RankKeys();
            else if (Tab == LobbyTab.Goals) GoalKeys();
            else if (nearOpen) NearKeys();
            else if (Tab == LobbyTab.Dress) DressKeys();
        }

        // One frame lower and unseen, then up into its place (.lt-page's transition); at once with 화면 흔들림 줄이기.
        static void Enter(VisualElement page)
        {
            if (page == null || GameSettings.ReduceShake) return;
            page.AddToClassList("lt-enter");
            page.schedule.Execute(() => page.RemoveFromClassList("lt-enter")).StartingIn(20);
        }

        // ---------- building helpers ----------

        static VisualElement Element(string classes, VisualElement parent, PickingMode picking = PickingMode.Ignore)
        {
            var e = new VisualElement { pickingMode = picking };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
            if (e.ClassListContains(WalnutPlate.ClassName)) WalnutPlate.On(e);
            parent?.Add(e);
            return e;
        }

        static Label Text(string text, string classes, VisualElement parent, bool display = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) label.AddToClassList(c);
            if (label.ClassListContains(WalnutPlate.ClassName)) WalnutPlate.On(label);
            if (display) RuntimePanels.Display(label);
            parent?.Add(label);
            return label;
        }

        // A line of one's own place in every language: `most` large, and smaller, down to `least`, when it comes out wider than the
        // place. By its measure, not by its letters: Russian is wider than Korean, and a name may be anything.
        internal static void KeepIn(Label label, float width, float most, float least) => KeepIn(label, () => width, most, least);

        // `place`: the room there is now, for a line whose neighbours come and go.
        static void KeepIn(Label label, Func<float> place, float most, float least)
        {
            if (label == null) return;
            string words = null;
            float chosen = most, had = 0f;
            // Its place may be the same whatever the words are, so new words are measured too.
            label.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            label.RegisterCallback<ChangeEvent<string>>(_ => Fit());

            void Fit()
            {
                float now = label.resolvedStyle.fontSize;
                if (now < 1f || string.IsNullOrEmpty(label.text)) return;
                float width = place();
                if (float.IsNaN(width) || width < 1f) return;
                if (words != label.text || Mathf.Abs(width - had) > 1f) { words = label.text; had = width; chosen = most; }
                float wide = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * most / now;
                float size = wide <= width ? most : Mathf.Max(least, Mathf.Floor(most * width / wide * 2f) / 2f);
                // Letters are not quite in proportion at every size: the same words only get smaller, or they went to and fro.
                chosen = Mathf.Min(chosen, size);
                if (Mathf.Abs(chosen - now) > 0.2f) label.style.fontSize = chosen;
            }
        }

        // What a row's other parts leave to this one.
        static float Room(VisualElement e)
        {
            var row = e.hierarchy.parent;
            if (row == null) return 0f;
            float room = row.contentRect.width - e.resolvedStyle.marginLeft - e.resolvedStyle.marginRight;
            foreach (var other in row.hierarchy.Children())
                if (other != e && other.resolvedStyle.display != DisplayStyle.None)
                    room -= other.layout.width + other.resolvedStyle.marginLeft + other.resolvedStyle.marginRight;
            return room;
        }

        // The same for a line made of several parts: drawn smaller as a whole, from its left end.
        internal static void KeepRowIn(VisualElement row, float width)
        {
            if (row == null) return;
            row.style.transformOrigin = new TransformOrigin(Length.Percent(0f), Length.Percent(50f));
            row.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float size = e.newRect.width > width ? width / e.newRect.width : 1f;
                row.style.scale = new Scale(new Vector3(size, size, 1f));
            });
        }

        // One word in Korean that other languages say in two ways: `key` is the table's line for this one.
        static string Sense(string ko, string key) => Loc.Lang == Loc.Source ? ko : Loc.T(key);

        // A button the fallback click path knows too.
        Button Pressable(string text, string classes, VisualElement parent, Action action)
        {
            var button = new Button { text = text, focusable = false };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) button.AddToClassList(c);
            WalnutPlate.On(button);
            button.clicked += action;
            actions[button] = action;
            parent?.Add(button);
            return button;
        }

        static readonly Dictionary<string, Texture2D> pieceIcons = new Dictionary<string, Texture2D>();

        // The chess icon (Resources/Loading/ChessIcons, the entrance screen's) of a piece and team.
        static void SetIcon(VisualElement element, PieceKind piece, int team)
        {
            string key = piece + (team == 1 ? "_Black" : "_White");
            if (!pieceIcons.TryGetValue(key, out var texture))
                pieceIcons[key] = texture = Resources.Load<Texture2D>("Loading/ChessIcons/" + key);
            element.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
        }

        // ---------- 전적 ----------

        // The record list's filter (0 every mode, 1 Pawn Rush, 2 Sword Fight, 3 rooms players made), as its buttons choose it.
        public void SelectRecordFilter(int filter)
        {
            recordFilter = Mathf.Clamp(filter, 0, 3);
            recordPageAt = 0;
            CloseRecordDetail();
            RefreshRecord();
        }

        // R1135 (JY's layout, the user 12-22: "버튼 JY그대로"; the lobby's click feel and colours; the piece the game's own model).
        void BuildRecord()
        {
            // Darker behind the list's title and notes: the hall's round window behind them made them hard to read (R739).
            recordShade = Element("layer", pageShade);
            Color dark = new Color(14 / 255f, 10 / 255f, 8 / 255f);
            Paint(recordShade, MenuArt.Ramp(false, MenuArt.HudBlend.Shade, (0f, Alpha(dark, 0f)), (.30f, Alpha(dark, .04f)), (.42f, Alpha(dark, .66f)), (1f, Alpha(dark, .72f))));
            // The left: the piece stands on its stand over this card (LobbyStage.Showcase, RecordStand); a solid card, as the
            // hall showing through made the numbers hard to read (R739).
            var card = Element("rc-card", recordPage);
            var most = Element("rc-most", card);
            Text(Loc.T("가장 많이 쓴 기물"), "rc-cap rc-most-cap", most);
            rcMost = Text("", "rc-most-name", most);
            // The last ten, the newest at the right: a win a tall gold-green bar, a loss a low red one.
            var strip = Element("rc-strip", card);
            for (int i = 0; i < rcTicks.Length; i++) rcTicks[i] = Element("rc-tick", strip);
            var pair = Element("rc-pair", card);
            var half = Element("rc-half", pair);
            rcRateCap = Text("", "rc-cap", half);
            rcRate = Text("—", "rc-num", half);
            rcTotals = Text("", "rc-small", half);
            Element("rc-line", pair);
            half = Element("rc-half", pair);
            rcLastCap = Text("", "rc-cap", half);
            rcLast = Text("—", "rc-num", half);
            // A mode's own three numbers (R736), while the list is filtered to that mode.
            rcStats = Element("rc-stats", card);
            for (int i = 0; i < rcStat.Length; i++)
            {
                var stat = Element("rc-stat", rcStats);
                rcStat[i] = Text("—", "rc-stat-value", stat);
                rcStatCap[i] = Text("", "rc-stat-cap", stat);
            }

            var list = Element("rc-list", recordPage);
            var head = Element("rc-list-head", list);
            var title = Text(Loc.T("최근 경기"), "rc-title", head);
            title.EnableInClassList("rc-title-long", Units(title.text) > 14);
            var filters = Element("pg-seg", head);
            // R1052: the first three are random matchmaking's matches; the fourth the rooms players made's, every mode.
            string[] names = { Loc.T("전체"), Loc.T(GameModes.KingRush.Name), Loc.T(GameModes.SwordFight.Name), Loc.T("방 생성 판") };
            for (int f = 0; f < rcFilters.Length; f++)
            {
                int index = f;
                rcFilters[f] = Pressable(names[f], "pg-pick rc-filter", filters, () => SelectRecordFilter(index));
            }

            var rows = Element("rc-rows", list);
            for (int i = 0; i < RowsPerPage; i++)
            {
                int slot = i;
                // One press opens the match's detail in the list's place (NetworkHudView.RecordDetail.cs); a double click
                // (R742) does the same - nothing there takes its second half.
                var row = new RecordRow { Root = Pressable("", "fb rc-row", rows, () => { if (slot < rcShown.Count) OpenRecordDetail(rcShown[slot]); }) };
                Element("rc-side", row.Root);
                row.Result = Text("", "rc-result", row.Root);
                var mode = Element("rc-mode-cell", row.Root);
                row.Dot = Element("cx-dot", mode);
                var modeTexts = Element("rc-mode-texts", mode);
                row.Mode = Text("", "rc-mode-text", modeTexts);
                // R745: the sides, and beside them a small mark on a match that counted for the 순위 boards.
                var size = Element("row rc-size-row", modeTexts);
                row.Size = Text("", "rc-size", size);
                row.Ranked = Text(Loc.T("순위"), "rc-ranked", size);
                var piece = Element("rc-piece-cell", row.Root);
                row.Icon = Element("rc-piece-icon", piece);
                row.Piece = Text("", "rc-piece-name", piece);
                var main = Element("rc-main-cell", row.Root);
                row.Main = Text("", "rc-main", main);
                row.Sub = Text("", "rc-sub", main);
                KeepIn(row.Sub, () => main.contentRect.width, 14f, 12f);   // R1161: two-digit numbers in it, a 4:3 window
                row.When = Text("", "rc-when", row.Root);
                Text(Loc.T("자세히 보기"), "rc-hint", row.Root);   // R802: under the pointer, in the time's place
                var next = new MenuMarks.IconMark(MenuMarks.Icon.Next, 2.4f);
                next.AddToClassList("rc-next");
                row.Root.Add(next);
                rcRows.Add(row);
            }
            rcEmpty = Text(Loc.T("아직 기록이 없습니다"), "rc-empty", rows);
            rcEmptySub = Text(Loc.T("온라인 경기를 완료하면 여기에 기록됩니다"), "rc-empty-sub", rows);
            rcEmptyGo = Pressable("", "fb fb-gold rc-empty-go", rows, () => { SetTab(LobbyTab.Play); OpenModeSelect(); });
            Text(Loc.T("게임 모드 선택"), "fb-text", rcEmptyGo);

            rcPager = Element("rc-pages", list);
            rcPrev = Pressable("‹", "ms-pick rc-page-btn", rcPager, () => { recordPageAt--; RefreshRecord(); });
            for (int i = 0; i < rcNumbers.Length; i++)
            {
                int slot = i;
                rcNumbers[i] = Pressable("", "ms-pick rc-page-btn", rcPager, () => { recordPageAt = recordFirstNumber + slot; RefreshRecord(); });
            }
            rcNext = Pressable("›", "ms-pick rc-page-btn", rcPager, () => { recordPageAt++; RefreshRecord(); });

            // R745: the totals are backed up on Steam (the progress board); the list of recent matches is this PC's own.
            // R1052: the totals are random matchmaking's; a room a player made's matches have their own filter.
            var notes = Element("rc-notes", list);
            Text(Loc.T("온라인 경기만 기록됩니다. 통계는 Steam에, 최근 경기 목록은 이 PC에 저장됩니다."), "rc-note", notes);
            Text(Loc.F("방 생성 판은 승률에 넣지 않고 따로 모으며, 최근 {0}판까지 보관합니다.", RecordBook.Kept), "rc-note", notes);
            BuildRecordDetail(list);
        }

        // R1161: ← → turn the list's pages, as its ‹ › do.
        void RecordKeys()
        {
            int by = LegacyKeys.Down(KeyCode.RightArrow) ? 1 : LegacyKeys.Down(KeyCode.LeftArrow) ? -1 : 0;
            if (by == 0 || RecordDetailOpen || !Visible(rcPager) || !(by > 0 ? rcNext : rcPrev).enabledSelf) return;
            MenuSound.Play(MenuSound.Kind.Page);
            recordPageAt += by;
            RefreshRecord();
        }

        // The first of the page numbers shown: a window of PageNumbers that follows the page.
        int recordFirstNumber;

        // "승리", "패배", "무승부", "탈주". The match's own word for a win is "승리!" (Victory!); the plain "승리" is a team's label
        // ("Winner").
        static string ResultWord(RecordResult result) =>
            result == RecordResult.Win ? Loc.T("승리!").TrimEnd('!', '！', ' ') : result == RecordResult.Loss ? Loc.T("패배")
            : result == RecordResult.Draw ? Loc.T("무승부") : RecordText.Badge(result);

        static string ResultClass(RecordResult result) =>
            result == RecordResult.Win ? "rc-won" : result == RecordResult.Loss ? "rc-lost" : result == RecordResult.Draw ? "rc-drew" : "rc-gone";

        static void MarkResult(VisualElement e, RecordResult? result)
        {
            foreach (var c in new[] { "rc-won", "rc-lost", "rc-drew", "rc-gone" }) e.RemoveFromClassList(c);
            if (result.HasValue) e.AddToClassList(ResultClass(result.Value));
        }

        static string WinsAndLosses(int wins, int losses, int draws) =>
            Loc.F("{0}승 {1}패", wins, losses) + (draws > 0 ? " " + Loc.F("{0}무", draws) : "");

        void RefreshRecord()
        {
            if (recordPage == null) return;
            RefreshRecordDetail();
            bool custom = recordFilter == 3;
            string mode = custom ? null : FilterModes[Mathf.Clamp(recordFilter, 0, 2)];
            var g = RecordGlance.Of(MatchRecords.Book, mode, custom);
            var t = g.Totals;
            for (int f = 0; f < rcFilters.Length; f++) Lit(rcFilters[f], f == recordFilter);

            // ---- the left ----
            rcMost.text = !g.HasPiece ? "—" : Loc.T(ChessPieces.Name(g.Piece)) + (g.PieceGames > 0 ? " (" + Loc.F("{0}판", g.PieceGames) + ")" : "");
            for (int i = 0; i < rcTicks.Length; i++)
            {
                int back = rcTicks.Length - 1 - i;
                MarkResult(rcTicks[i], back < g.Last.Count ? g.Last[back] : (RecordResult?)null);
            }
            // Rooms players made count for no win rate (R1052): how many instead.
            rcRateCap.text = custom ? Loc.T("방 생성 판") : Loc.T("승률");
            rcRate.text = custom ? Loc.F("{0}판", t.Games) : RecordText.Rate(t.Wins, t.Games);
            rcTotals.text = custom ? WinsAndLosses(t.Wins, t.AllLosses, t.Draws)
                : Loc.F("{0}판 {1}승 {2}패", t.Games, t.Wins, t.AllLosses) + (t.Draws > 0 ? " " + Loc.F("{0}무", t.Draws) : "");
            rcLastCap.text = Loc.F("최근 {0}경기", g.Last.Count > 0 ? g.Last.Count : RecordGlance.Strip);
            rcLast.text = g.Last.Count > 0 ? WinsAndLosses(g.LastWins, g.LastLosses, g.LastDraws) : "—";
            rcLast.EnableInClassList("rc-num-long", Units(rcLast.text) > 9);
            Show(rcStats, mode != null);
            if (mode == GameModes.SwordFight.Key)
            {
                Stat(0, t.Knockouts.ToString(), Loc.T("내가 떨어뜨림"));
                Stat(1, t.Falls.ToString(), Loc.T("떨어짐"));
                Stat(2, t.BestKnockouts.ToString(), Loc.T("한 판 최다 떨어뜨림"));
            }
            else if (mode != null)
            {
                Stat(0, t.BestFinish >= 0 ? MatchResult.Clock(t.BestFinish) : "—", Loc.T("가장 빠른 도착"));
                Stat(1, Loc.F("{0}번", t.Firsts), Loc.T("1위 도착"));
                Stat(2, Loc.F("{0}번", t.NotFinished), Loc.T("도착 못 함"));
            }
            void Stat(int i, string value, string caption) { rcStat[i].text = value; rcStatCap[i].text = caption; }
            if (recordPiece != g.Piece)
            {
                recordPiece = g.Piece;
                if (Tab == LobbyTab.Record) SetStage();
            }

            // ---- the list ----
            var shown = g.Matches;
            int pages = Mathf.Max(1, (shown.Count + RowsPerPage - 1) / RowsPerPage);
            recordPageAt = Mathf.Clamp(recordPageAt, 0, pages - 1);
            recordFirstNumber = Mathf.Clamp(recordPageAt - PageNumbers / 2, 0, Mathf.Max(0, pages - PageNumbers));
            Show(rcPager, pages > 1);
            Enable(rcPrev, recordPageAt > 0);
            Enable(rcNext, recordPageAt < pages - 1);
            for (int i = 0; i < rcNumbers.Length; i++)
            {
                int page = recordFirstNumber + i;
                Show(rcNumbers[i], page < pages);
                rcNumbers[i].text = (page + 1).ToString();
                rcNumbers[i].EnableInClassList("ms-pick-on", page == recordPageAt);
            }

            var now = DateTime.Now;
            var offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.UtcNow);
            rcShown.Clear();
            for (int i = 0; i < rcRows.Count; i++)
            {
                int at = recordPageAt * RowsPerPage + i;
                var row = rcRows[i];
                bool has = at < shown.Count;
                Show(row.Root, has);
                if (!has) continue;
                var r = shown[at];
                rcShown.Add(r);
                MarkResult(row.Root, r.Result);
                row.Result.text = ResultWord(r.Result);
                row.Result.EnableInClassList("rc-result-long", Units(row.Result.text) > 7);
                bool sword = r.Mode == GameModes.SwordFight.Key;
                row.Dot.EnableInClassList("cx-dot-pr", !sword);
                row.Dot.EnableInClassList("cx-dot-sf", sword);
                row.Mode.text = RecordText.ModeName(r.Mode);
                row.Mode.EnableInClassList("rc-mode-long", Units(row.Mode.text) > 13);
                row.Size.text = RecordText.Size(r);
                Show(row.Ranked, r.Ranked && SteamEdition.Leaderboards);
                SetIcon(row.Icon, r.Piece, 0);
                row.Piece.text = Loc.T(ChessPieces.Name(r.Piece));
                row.Main.text = RecordText.Headline(r);
                row.Main.EnableInClassList("rc-main-long", Units(row.Main.text) > 18);
                Show(row.Main, row.Main.text != "");
                row.Sub.text = RecordText.Sub(r);
                Show(row.Sub, row.Sub.text != "");
                row.When.text = RecordText.When(r.When, now, offset);
            }
            Show(rcEmpty, shown.Count == 0);
            Show(rcEmptySub, shown.Count == 0);
            Show(rcEmptyGo, shown.Count == 0 && CanOpenModeSelect(msModel));
        }
    }
}

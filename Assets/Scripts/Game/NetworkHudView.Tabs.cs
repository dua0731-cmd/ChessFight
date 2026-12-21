using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The lobby's tabs at the top: 플레이 (the party, the modes, the start), 기물 도감, 전적 and (R743) 순위.
    // R1129: 도전과제 and 상점 (the approved PC lobby's top bar) come after the old four, which keep their numbers.
    public enum LobbyTab { Play, Codex, Record, Rank, Goals, Shop }

    // R736 (user 11-21: "도감 A + 전적 A", the mock-up https://claude.ai/artifact/37oLnyQwLavWDdPo5x2ScH): the top bar's
    // 기물 도감 and 전적 open pages over the lobby in place of the play HUD (Docs/Architecture/UI.md §3-1).
    //  - 기물 도감: the six pieces down the left, the chosen one big on the lobby's board (LobbyStage.Showcase; drag to
    //    turn it), and on the right its stats, its skills in both modes and this player's matches with it.
    //  - 전적: the overall rate and each mode's totals on the left, the recent matches on the right a page at a time
    //    (MatchRecords, Core RecordBook).
    // Built in code over NetworkHud.uxml's tabs (tab-play, tab-codex, tab-record); the play HUD (class play-only) is
    // hidden by visibility while another tab is up, so Render's own show / hide of it never fights this.
    public sealed partial class NetworkHudView
    {
        public event Action<LobbyTab> TabChanged;
        // The piece and team the codex shows (0 white, 1 black).
        public event Action<PieceKind, int> CodexPiece;
        // Degrees to turn the codex piece by (the pointer dragged across the stage).
        public event Action<float> CodexSpin;

        public LobbyTab Tab { get; private set; } = LobbyTab.Play;
        public PieceKind CodexKind => CodexOrder[codexAt];
        public int CodexTeam => codexTeam;

        // The codex's list, in the chess value order.
        static readonly PieceKind[] CodexOrder = { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King };
        const int RowsPerPage = 8;

        int codexAt, codexTeam;
        readonly Dictionary<LobbyTab, Button> tabButtons = new Dictionary<LobbyTab, Button>();
        VisualElement lobbyRoot, pageShade, codexPage, recordPage;

        // ---------- codex widgets ----------
        readonly List<(Button button, VisualElement icon, Label sub)> codexItems = new List<(Button, VisualElement, Label)>();
        Button codexWhite, codexBlack;
        Label cxEn, cxName, cxWhere, cxPrNone, cxSfF, cxSfE, cxSfFLine, cxSfELine, cxSfNone, cxRecord;
        VisualElement cxPrRows, cxSfSkillF, cxSfSkillE, cxImmune;
        // R1110 (team list item 4): each skill's logo and a looping clip of the skill (the row under the pointer, else the first)
        VisualElement cxSfLogoF, cxSfLogoE;
        UnityEngine.UIElements.Image cxPrClip, cxSfClip;
        CodexSkillMedia.Clip cxPrClipNow, cxSfClipNow;
        float cxClipSince;
        // QA 13: the codex panel's scrolled view, its content and the bar's thumb; how far it is scrolled (px)
        VisualElement cxView, cxBody, cxThumb;
        float cxScroll;

        void CodexScrollTo(float to)
        {
            if (cxView == null || cxBody == null) return;
            float viewH = cxView.resolvedStyle.height, bodyH = cxBody.resolvedStyle.height;
            if (float.IsNaN(viewH) || float.IsNaN(bodyH)) return;
            float max = Mathf.Max(0f, bodyH - viewH);
            cxScroll = Mathf.Clamp(to, 0f, max);
            cxBody.style.top = -cxScroll;
            bool scrolls = max > .5f;
            if (cxThumb?.parent != null)
            {
                cxThumb.parent.style.display = scrolls ? DisplayStyle.Flex : DisplayStyle.None;
                if (scrolls)
                {
                    float share = Mathf.Clamp01(viewH / bodyH);
                    cxThumb.style.height = Length.Percent(share * 100f);
                    cxThumb.style.top = Length.Percent((1f - share) * (cxScroll / max) * 100f);
                }
            }
        }
        readonly List<(VisualElement fill, Label value)> cxBars = new List<(VisualElement, Label)>();
        bool spinning;
        float spinX;

        // ---------- record widgets ----------
        Label rcRate, rcTotals, rcEmpty, rcEmptySub, rcPage;
        readonly Label[] rcModeSum = new Label[2];
        readonly VisualElement[] rcModeFill = new VisualElement[2];
        readonly Label[,] rcStat = new Label[2, 3];
        readonly Button[] rcFilters = new Button[4];
        Button rcPrev, rcNext;
        int recordFilter, recordPageAt;   // filter: 0 every mode, 1 Pawn Rush, 2 Sword Fight, 3 rooms players made (R1052)
        sealed class RecordRow
        {
            public VisualElement Root, Dot, Icon;
            public Label Badge, Mode, Piece, Main, Sub, Size, When, Ranked;
        }
        readonly List<RecordRow> rcRows = new List<RecordRow>();
        // R742: the record on each row of the page shown (for the double click).
        readonly List<MatchRecord> rcShown = new List<MatchRecord>();

        static readonly string[] FilterModes = { null, GameModes.KingRush.Key, GameModes.SwordFight.Key };

        void BuildTabs()
        {
            lobbyRoot = root.Q(className: "lobby") ?? root;
            Tabbed(LobbyTab.Play, "tab-play");
            Tabbed(LobbyTab.Codex, "tab-codex");
            Tabbed(LobbyTab.Record, "tab-record");
            Tabbed(LobbyTab.Rank, "tab-rank");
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
            lobbyRoot.Insert(at, rankPage);
            lobbyRoot.Insert(at, recordPage);
            lobbyRoot.Insert(at, codexPage);
            lobbyRoot.Insert(at, pageShade);
            BuildCodex();
            BuildRecord();
            BuildRanking();
            foreach (var page in new[] { pageShade, codexPage, recordPage, rankPage }) page.style.display = DisplayStyle.None;
            MatchRecords.Changed += OnRecordsChanged;
            Rankings.Changed += OnRankingsChanged;
        }

        void Tabbed(LobbyTab tab, string name)
        {
            var button = Bind(root, name, () => SetTab(tab));
            if (button != null) tabButtons[tab] = button;
        }

        void OnRecordsChanged()
        {
            if (Tab == LobbyTab.Record) RefreshRecord();
            if (Tab == LobbyTab.Codex) RefreshCodex();
            if (Tab == LobbyTab.Rank) RefreshRanking();
        }

        // Shows a tab: its page, its rule under the name, the 3D stage's showcase (through TabChanged).
        public void SetTab(LobbyTab tab, bool force = false)
        {
            if (Tab == tab && !force) return;
            var before = Tab;
            Tab = tab;
            bool away = tab != LobbyTab.Play;
            lobbyRoot?.EnableInClassList("tab-away", away);
            Show(pageShade, tab == LobbyTab.Record || tab == LobbyTab.Rank);
            Show(codexPage, tab == LobbyTab.Codex);
            Show(recordPage, tab == LobbyTab.Record);
            Show(rankPage, tab == LobbyTab.Rank);
            foreach (var pair in tabButtons)
            {
                bool on = pair.Key == tab;
                pair.Value.EnableInClassList("a-tab-on", on);
                var rule = pair.Value.parent?.Q(className: "a-tab-rule");
                if (rule != null) rule.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (away)
            {
                CloseModeSelect(false);   // R1009
                CloseVoiceMenu();
                Close(partyPanel);
                Close(friendsPanel);
                Close(detailsPanel);
            }
            if (tab == LobbyTab.Codex) RefreshCodex();
            CloseRecordDetail();   // R742: a tab always opens on its own first view
            if (tab == LobbyTab.Record) { recordPageAt = 0; RefreshRecord(); }
            if (tab == LobbyTab.Rank) OpenRanking();
            if (!force) TabChanged?.Invoke(tab);   // Take the backdrop after hiding the outgoing figures.
            ShellOnTab(before, tab);
        }

        // ---------- building helpers ----------

        static VisualElement Element(string classes, VisualElement parent, PickingMode picking = PickingMode.Ignore)
        {
            var e = new VisualElement { pickingMode = picking };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
            parent?.Add(e);
            return e;
        }

        // R790: the result badge is 52 px wide (.rc-badge). A word longer than five letters (Russian "Победа",
        // "Поражение") gets a smaller size on one line instead of breaking in two; shorter words keep the sheet's 13 px.
        static void FitBadge(Label badge)
        {
            int n = badge.text?.Length ?? 0;
            badge.style.whiteSpace = WhiteSpace.NoWrap;
            badge.style.fontSize = n <= 5 ? new StyleLength(StyleKeyword.Null) : new StyleLength(n <= 6 ? 11f : 9f);
        }

        static Label Text(string text, string classes, VisualElement parent, bool display = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) label.AddToClassList(c);
            if (display) RuntimePanels.Display(label);
            parent?.Add(label);
            return label;
        }

        // A button the fallback click path knows too.
        Button Pressable(string text, string classes, VisualElement parent, Action action)
        {
            var button = new Button { text = text, focusable = false };
            foreach (var c in classes.Split(' ')) if (c.Length > 0) button.AddToClassList(c);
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

        // ---------- 기물 도감 ----------

        void BuildCodex()
        {
            var list = Element("cx-list", codexPage);
            Text("PIECES · " + CodexOrder.Length, "a-kicker cx-kicker", list);
            for (int i = 0; i < CodexOrder.Length; i++)
            {
                int index = i;
                var button = Pressable("", "cx-item", list, () => PickCodex(index));
                var icon = Element("cx-icon", button);
                var texts = Element("cx-texts", button);
                Text(Loc.T(ChessPieces.Name(CodexOrder[i])), "cx-item-name", texts);
                var sub = Text(Availability(CodexOrder[i]).short_, "cx-item-sub", texts);
                codexItems.Add((button, icon, sub));
            }
            Text(Loc.T("팀 색으로 보기"), "a-label cx-team-label", list);
            var seg = Element("row cx-team-tabs", list);
            codexWhite = Pressable(Loc.T("백"), "cx-seg", seg, () => SetCodexTeam(0));
            codexBlack = Pressable(Loc.T("흑"), "cx-seg", seg, () => SetCodexTeam(1));

            // The stage: the board shows through; a drag across it turns the piece.
            var stage = Element("cx-stage", codexPage, PickingMode.Position);
            Text(Loc.T("드래그해서 돌려 보기"), "cx-hint", stage);
            stage.RegisterCallback<PointerDownEvent>(e =>
            {
                spinning = true;
                spinX = e.position.x;
                stage.CapturePointer(e.pointerId);
            });
            stage.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!spinning) return;
                float dx = e.position.x - spinX;
                spinX = e.position.x;
                // R738 (user 11-21: "왼쪽으로 마우스로 돌리면 화면에서 왼쪽으로 돌아야 하는데 반대가 됐어"): the piece's front follows
                // the pointer - a drag to the left turns it to the left on the screen.
                if (Mathf.Abs(dx) > 0f) CodexSpin?.Invoke(-dx * .6f);
            });
            stage.RegisterCallback<PointerUpEvent>(e =>
            {
                spinning = false;
                if (stage.HasPointerCapture(e.pointerId)) stage.ReleasePointer(e.pointerId);
            });
            stage.RegisterCallback<PointerCaptureOutEvent>(_ => spinning = false);

            var panel = Element("lt-card cx-panel", codexPage, PickingMode.Position);
            seg.RemoveFromHierarchy();
            panel.Add(seg);
            cxEn = Text("", "a-kicker", panel);
            cxName = Text("", "cx-name", panel, true);
            cxWhere = Text("", "cx-where", panel);

            // QA 13 (2026-12-09: "기물 도감의 설명 텍스트들이 길면 하단이 잘림. 스크롤 도입 필요"): the stats and both modes' skills
            // sit in a clipped view the mouse wheel scrolls, above the record button that stays
            // at the panel's foot. Plain VisualElements, as the settings window's own scroller (no ScrollView: the HUD has
            // no theme, HANDOFF §4 rule 6).
            cxView = Element("cx-scroll", panel, PickingMode.Position);
            var body = cxBody = Element("cx-scroll-body", cxView);
            var bar = Element("cx-scroll-bar", cxView);
            cxThumb = Element("cx-scroll-thumb", bar);
            cxView.RegisterCallback<WheelEvent>(e => { CodexScrollTo(cxScroll + Mathf.Sign(e.delta.y) * 48f); e.StopPropagation(); });
            cxView.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));
            cxBody.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));

            var stats = Element("cx-section", body);
            Text(Loc.T("능력치"), "a-label", stats);
            foreach (var label in new[] { Loc.T("무게"), Loc.T("이동"), Loc.T("오르기") })
            {
                var row = Element("cx-bar-row", stats);
                Text(label, "cx-bar-label", row);
                var track = Element("cx-bar-track", row);
                var fill = Element("cx-bar-fill", track);
                var value = Text("", "cx-bar-value", row);
                cxBars.Add((fill, value));
            }
            var tags = Element("cx-tags", stats);
            Text(Loc.T("질주 가능"), "cx-tag", tags);
            cxImmune = Text(Loc.T("눌림 · 비틀거림 면역"), "cx-tag cx-tag-gold", tags);

            Element("cx-rule", body);

            var pr = Element("cx-section", body);
            var prHead = Element("cx-mode-head", pr);
            Element("cx-dot cx-dot-pr", prHead);
            Text(Loc.T("폰 러쉬"), "a-label cx-mode-label", prHead);
            // R997: the rows are the game's default loadout's skills (refreshed with the piece; see RefreshCodex).
            cxPrRows = Element("cx-rows", pr);
            cxPrNone = Text(Loc.T("이 모드에는 등장하지 않습니다"), "cx-none", pr);
            cxPrClip = ClipView(pr, () => cxPrClipNow);

            var sf = Element("cx-section", body);
            var sfHead = Element("cx-mode-head", sf);
            Element("cx-dot cx-dot-sf", sfHead);
            Text(Loc.T("소드 파이트"), "a-label cx-mode-label", sfHead);
            cxSfSkillF = Element("cx-skill", sf);
            cxSfLogoF = Logo(null, cxSfSkillF);
            Text("F", "cx-key", cxSfSkillF);
            cxSfF = Text("", "cx-skill-name", cxSfSkillF);
            cxSfFLine = Text("", "cx-skill-line", sf);
            cxSfSkillE = Element("cx-skill", sf);
            cxSfLogoE = Logo(null, cxSfSkillE);
            Text("E", "cx-key", cxSfSkillE);
            cxSfE = Text("", "cx-skill-name", cxSfSkillE);
            cxSfELine = Text("", "cx-skill-line", sf);
            cxSfNone = Text(Loc.T("선택할 수 없는 기물입니다"), "cx-none", sf);
            cxSfClip = ClipView(sf, () => cxSfClipNow);
            cxSfSkillF.pickingMode = PickingMode.Position;
            cxSfSkillE.pickingMode = PickingMode.Position;
            cxSfSkillF.RegisterCallback<PointerEnterEvent>(_ => PlaySfClip(false));
            cxSfSkillE.RegisterCallback<PointerEnterEvent>(_ => PlaySfClip(true));

            // (the view grows to fill the panel above the record button; QA 13)
            var record = Pressable("", "cx-record", panel, () => SetTab(LobbyTab.Record));
            cxRecord = Text("", "cx-record-text", record);
            // R802 (user: "줄이 넘어가서 보기 안좋아 그냥 내 기록, 자세히 보기만 해"): short words that fit one line
            Text(Loc.T("자세히 보기"), "cx-record-go", record);
        }

        // Where a piece comes from in each mode: the list's short line and the panel's longer one.
        static (string short_, string long_) Availability(PieceKind kind)
        {
            bool rush = kind == PieceKind.Pawn || PawnRushPromotion.Pieces.Contains(kind);
            bool sword = SwordMatchRules.Pickable.Contains(kind);
            if (kind == PieceKind.Pawn) return (Loc.T("폰 러쉬 시작 기물"), Loc.T("폰 러쉬에서 모두 폰으로 시작 · 소드 파이트 선택 불가"));
            if (rush && sword) return (Loc.T("두 모드"), Loc.T("폰 러쉬 승격 가능 · 소드 파이트 선택 가능"));
            if (sword) return (Loc.T("소드 파이트 전용"), Loc.T("소드 파이트 선택 가능 · 폰 러쉬 등장 안 함"));
            return (Loc.T("폰 러쉬 전용"), Loc.T("폰 러쉬 승격 가능 · 소드 파이트 선택 불가"));
        }

        // The codex's piece and team, as a click on the list and the 백 / 흑 buttons would choose them.
        public void SelectCodex(PieceKind kind, int team)
        {
            codexTeam = team == 1 ? 1 : 0;
            PickCodex(Array.IndexOf(CodexOrder, kind));
        }

        // The record list's filter (0 every mode, 1 Pawn Rush, 2 Sword Fight, 3 rooms players made), as its buttons choose it.
        public void SelectRecordFilter(int filter)
        {
            recordFilter = Mathf.Clamp(filter, 0, 3);
            recordPageAt = 0;
            CloseRecordDetail();
            RefreshRecord();
        }

        void PickCodex(int index)
        {
            if (index < 0 || index >= CodexOrder.Length) return;
            codexAt = index;
            RefreshCodex();
            CodexPiece?.Invoke(CodexKind, codexTeam);
        }

        void SetCodexTeam(int team)
        {
            codexTeam = team == 1 ? 1 : 0;
            RefreshCodex();
            CodexPiece?.Invoke(CodexKind, codexTeam);
        }

        void RefreshCodex()
        {
            if (codexPage == null) return;
            cxScroll = 0f;   // QA 13: a new piece starts at its top
            if (cxBody != null) cxBody.style.top = 0f;
            for (int i = 0; i < codexItems.Count; i++)
            {
                codexItems[i].button.EnableInClassList("cx-item-on", i == codexAt);
                if (codexTeam == 0) codexItems[i].icon.style.backgroundImage = new StyleBackground(LobbyArt.Court("piece" + i));
                else SetIcon(codexItems[i].icon, CodexOrder[i], codexTeam);
            }
            codexWhite?.EnableInClassList("cx-seg-on", codexTeam == 0);
            codexBlack?.EnableInClassList("cx-seg-on", codexTeam == 1);

            var kind = CodexKind;
            var stats = ChessPieces.Stats(kind);
            cxEn.text = kind.ToString().ToUpperInvariant();
            cxName.text = Loc.T(ChessPieces.Name(kind));
            cxWhere.text = Availability(kind).long_;
            Bar(0, stats.Weight, 3f);
            Bar(1, stats.Move, 1f);
            Bar(2, stats.Climb, 1f);
            Show(cxImmune, stats.StatusImmune);

            bool rush = kind == PieceKind.Pawn || PawnRushPromotion.Pieces.Contains(kind);
            Show(cxPrRows, rush);
            Show(cxPrNone, !rush);
            cxPrRows.Clear();
            if (rush)
            {
                // R997: the game's default loadout (PawnRushPromotion.DefaultRows); without it, the older names.
                var rows = PawnRushPromotion.DefaultRows?.Invoke(kind);
                if (rows == null || rows.Length == 0)
                    rows = new[] { ("F", PawnRushPromotion.SkillName(kind), PawnRushPromotion.SkillLine(kind)) };
                var files = PawnRushPromotion.DefaultFiles?.Invoke(kind);
                cxPrClipNow = null;
                for (int i = 0; i < rows.Length; i++)
                {
                    var (key, name, line) = rows[i];
                    string file = files != null && i < files.Length ? files[i] : null;
                    var row = Element("cx-skill", cxPrRows, PickingMode.Position);
                    Logo(CodexSkillMedia.PawnRushIcon(file), row);
                    var clip = CodexSkillMedia.PawnRushClip(file);
                    if (cxPrClipNow == null) cxPrClipNow = clip;
                    if (clip != null)
                        row.RegisterCallback<PointerEnterEvent>(_ => { if (cxPrClipNow != clip) { cxPrClipNow = clip; cxClipSince = Time.realtimeSinceStartup; } });
                    Text(key, "cx-key", row);
                    Text(Loc.T(name), "cx-skill-name", row);
                    Text(Loc.T(line), "cx-skill-line", cxPrRows);
                }
            }

            bool sword = SwordMatchRules.Pickable.Contains(kind);
            Show(cxSfSkillF, sword);
            Show(cxSfFLine, sword);
            Show(cxSfSkillE, sword);
            Show(cxSfELine, sword);
            Show(cxSfNone, !sword);
            cxSfF.text = sword ? Loc.T(SwordSkillNames.Skill(kind)) : "";
            cxSfFLine.text = sword ? Loc.T(SwordSkillNames.SkillLine(kind)) : "";
            cxSfE.text = sword ? Loc.T(SwordSkillNames.Edge(kind)) : "";
            cxSfELine.text = sword ? Loc.T(SwordSkillNames.EdgeLine(kind)) : "";
            SetLogo(cxSfLogoF, sword ? CodexSkillMedia.SwordIcon(kind, false, codexTeam) : null);
            SetLogo(cxSfLogoE, sword ? CodexSkillMedia.SwordIcon(kind, true, codexTeam) : null);
            cxSfClipNow = sword ? CodexSkillMedia.SwordClip(kind, false) ?? CodexSkillMedia.SwordClip(kind, true) : null;
            if (!rush) cxPrClipNow = null;
            cxClipSince = Time.realtimeSinceStartup;
            Show(cxPrClip, cxPrClipNow != null);
            Show(cxSfClip, cxSfClipNow != null);

            var book = MatchRecords.Book;
            int games = book.PieceGames[(int)kind], wins = book.PieceWins[(int)kind];
            cxRecord.text = games > 0 ? Loc.F("내 기록 · <color=#E2B866>{0}판 {1}승</color>", games, wins) : Loc.T("내 기록");
        }

        // R1110: a skill's logo square at the row's start (hidden when the skill has none).
        static VisualElement Logo(Texture2D tex, VisualElement parent)
        {
            var logo = Element("cx-logo", parent);
            SetLogo(logo, tex);
            return logo;
        }

        static void SetLogo(VisualElement logo, Texture2D tex)
        {
            if (logo == null) return;
            logo.style.backgroundImage = tex != null ? new StyleBackground(tex) : new StyleBackground(StyleKeyword.None);
            Show(logo, tex != null);
        }

        void PlaySfClip(bool edge)
        {
            var clip = CodexSkillMedia.SwordClip(CodexKind, edge);
            if (clip == null || clip == cxSfClipNow) return;
            cxSfClipNow = clip;
            cxClipSince = Time.realtimeSinceStartup;
            Show(cxSfClip, true);
        }

        // R1110: a 16:9 box that loops the clip `current` gives (the sheets of Tools/Make-SkillGifSheets.ps1), about 30 frames a second.
        // An Image with a moving uv, not an IMGUIContainer: Unity refuses IMGUIContainer in a runtime panel (the box stayed blank).
        UnityEngine.UIElements.Image ClipView(VisualElement parent, Func<CodexSkillMedia.Clip> current)
        {
            var view = new UnityEngine.UIElements.Image { scaleMode = ScaleMode.ScaleToFit };
            view.AddToClassList("cx-clip");
            view.pickingMode = PickingMode.Ignore;
            parent.Add(view);
            view.schedule.Execute(() =>
            {
                if (view.resolvedStyle.display == DisplayStyle.None) return;
                var clip = current();
                if (clip == null || clip.Sheet == null) { view.image = null; return; }
                view.image = clip.Sheet;
                view.uv = clip.Frame(Time.realtimeSinceStartup - cxClipSince);
            }).Every(33);
            return view;
        }

        void Bar(int i, float value, float max)
        {
            if (i >= cxBars.Count) return;
            cxBars[i].fill.style.width = Length.Percent(Mathf.Clamp01(value / max) * 100f);
            cxBars[i].value.text = "×" + value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        // ---------- 전적 ----------

        void BuildRecord()
        {
            // R739 (user 11-21: the lobby's hall showed through and the record was hard to read): solid cards (lt-card),
            // not the lobby's see-through glass (a-panel), the overall rate on one too.
            var left = Element("rc-left", recordPage);
            var summary = Element("lt-card rc-summary", left);
            Text("MATCH RECORD", "a-kicker", summary);
            var rateRow = Element("rc-rate-row", summary);
            rcRate = Text("—", "rc-rate", rateRow, true);
            var rateTexts = Element("rc-rate-texts", rateRow);
            Text(Loc.T("전체 승률"), "rc-rate-cap", rateTexts);
            rcTotals = Text("", "rc-rate-sum", rateTexts);

            string[,] captions = { { Loc.T("가장 빠른 도착"), Loc.T("1위 도착"), Loc.T("도착 못 함") }, { Loc.T("내가 떨어뜨림"), Loc.T("떨어짐"), Loc.T("한 판 최다 떨어뜨림") } };
            for (int m = 0; m < 2; m++)
            {
                var card = Element("lt-card rc-mode", left);
                var head = Element("rc-mode-head", card);
                var name = Element("row", head);
                Element(m == 0 ? "cx-dot cx-dot-pr" : "cx-dot cx-dot-sf", name);
                Text(Loc.T(m == 0 ? GameModes.KingRush.Name : GameModes.SwordFight.Name), "rc-mode-name", name);
                rcModeSum[m] = Text("", "rc-mode-sum", head);
                var bar = Element("rc-bar", card);
                rcModeFill[m] = Element("rc-bar-fill", bar);
                var statsRow = Element("rc-stats", card);
                for (int s = 0; s < 3; s++)
                {
                    var stat = Element("rc-stat", statsRow);
                    rcStat[m, s] = Text("—", "rc-stat-value", stat, true);
                    Text(captions[m, s], "rc-stat-cap", stat);
                }
            }
            // R745: the totals are backed up on Steam (the progress board); the list of recent matches is this PC's own.
            Text(Loc.T("온라인 경기만 기록됩니다 · 통계는 Steam에, 최근 경기 목록은 이 PC에 저장됩니다"), "rc-note", left);
            // R1052: the totals above are random matchmaking's; a room a player made's matches have their own filter.
            Text(Loc.T("방 생성 판은 승률에 넣지 않고 따로 모읍니다"), "rc-note", left);

            var list = Element("lt-card rc-list", recordPage, PickingMode.Position);
            var head2 = Element("rc-list-head", list);
            var filters = Element("row", head2);
            for (int f = 0; f < rcFilters.Length; f++)
            {
                int index = f;
                rcFilters[f] = Pressable("", "rc-filter", filters, () => { recordFilter = index; recordPageAt = 0; RefreshRecord(); });
            }
            var pager = Element("rc-pager", head2);
            rcPrev = Pressable("‹", "rc-page-btn", pager, () => { recordPageAt--; RefreshRecord(); });
            rcPage = Text("1 / 1", "rc-page", pager);
            rcNext = Pressable("›", "rc-page-btn", pager, () => { recordPageAt++; RefreshRecord(); });

            var rows = Element("rc-rows", list);
            for (int i = 0; i < RowsPerPage; i++)
            {
                var row = new RecordRow { Root = Element("rc-row", rows) };
                row.Badge = Text("", "rc-badge", row.Root);
                var mode = Element("rc-mode-cell", row.Root);
                row.Dot = Element("cx-dot", mode);
                row.Mode = Text("", "rc-mode-text", mode);
                var piece = Element("rc-piece-cell", row.Root);
                row.Icon = Element("rc-piece-icon", piece);
                row.Piece = Text("", "rc-piece-name", piece);
                var main = Element("rc-main-cell", row.Root);
                row.Main = Text("", "rc-main", main);
                row.Sub = Text("", "rc-sub", main);
                // R745: the sides, and under them a small mark on a match that counted for the 순위 boards.
                var size = Element("rc-size-cell", row.Root);
                row.Size = Text("", "rc-size", size);
                row.Ranked = Text(Loc.T("순위"), "rc-ranked", size);
                row.When = Text("", "rc-when", row.Root);
                // R742: a double click opens the match's detail in the list's place (NetworkHudView.RecordDetail.cs).
                Text(Loc.T("자세히 보기"), "rc-hint", row.Root);
                row.Root.pickingMode = PickingMode.Position;
                int slot = i;
                row.Root.RegisterCallback<ClickEvent>(e =>
                {
                    if (e.clickCount < 2 || slot >= rcShown.Count) return;
                    MenuSound.Play(MenuSound.Kind.Open);
                    OpenRecordDetail(rcShown[slot]);
                });
                rcRows.Add(row);
            }
            rcEmpty = Text(Loc.T("아직 기록이 없습니다"), "rc-empty", rows);
            rcEmptySub = Text(Loc.T("온라인 경기를 완료하면 여기에 기록됩니다"), "rc-empty-sub", rows);
            Text(Loc.F("최근 {0}판까지 보관", RecordBook.Kept), "rc-foot", list);
            BuildRecordDetail(list);
        }

        void RefreshRecord()
        {
            if (recordPage == null) return;
            var book = MatchRecords.Book;
            var all = book.All;
            rcRate.text = RecordText.Rate(all.Wins, all.Games);
            rcTotals.text = Loc.F("{0}판 · {1}승 {2}패", all.Games, all.Wins, all.AllLosses) + (all.Draws > 0 ? " " + Loc.F("{0}무", all.Draws) : "");

            for (int m = 0; m < 2; m++)
            {
                var t = book.Mode(m == 0 ? GameModes.KingRush.Key : GameModes.SwordFight.Key);
                rcModeSum[m].text = Loc.F("{0}판 · {1}승 {2}패", t.Games, t.Wins, t.AllLosses) + $" · <color=#E2B866>{RecordText.Rate(t.Wins, t.Games)}</color>";
                rcModeFill[m].style.width = Length.Percent(t.Games > 0 ? 100f * t.Wins / t.Games : 0f);
                if (m == 0)
                {
                    rcStat[0, 0].text = t.BestFinish >= 0 ? MatchResult.Clock(t.BestFinish) : "—";
                    rcStat[0, 1].text = Loc.F("{0}번", t.Firsts);
                    rcStat[0, 2].text = Loc.F("{0}번", t.NotFinished);
                }
                else
                {
                    rcStat[1, 0].text = t.Knockouts.ToString();
                    rcStat[1, 1].text = t.Falls.ToString();
                    rcStat[1, 2].text = t.BestKnockouts.ToString();
                }
            }

            // R1052: the first three are random matchmaking's matches; the fourth the rooms players made's, every mode.
            string[] names = { Loc.T("전체"), Loc.T(GameModes.KingRush.Name), Loc.T(GameModes.SwordFight.Name), Loc.T("방 생성 판") };
            for (int f = 0; f < rcFilters.Length; f++)
            {
                int games = f == 3 ? book.CustomAll.Games : f == 0 ? all.Games : book.Mode(FilterModes[f]).Games;
                rcFilters[f].text = names[f] + " " + games;
                rcFilters[f].EnableInClassList("rc-filter-on", f == recordFilter);
            }

            var shown = recordFilter == 3 ? book.Recent.Where(r => r.Custom).ToList()
                : book.Recent.Where(r => !r.Custom && (FilterModes[Mathf.Clamp(recordFilter, 0, 2)] is string mode ? r.Mode == mode : true)).ToList();
            int pages = Mathf.Max(1, (shown.Count + RowsPerPage - 1) / RowsPerPage);
            recordPageAt = Mathf.Clamp(recordPageAt, 0, pages - 1);
            rcPage.text = (recordPageAt + 1) + " / " + pages;
            rcPrev.SetEnabled(recordPageAt > 0);
            rcNext.SetEnabled(recordPageAt < pages - 1);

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
                row.Badge.text = Loc.T(RecordText.Badge(r.Result));
                FitBadge(row.Badge);
                foreach (var c in new[] { "rc-badge-win", "rc-badge-loss", "rc-badge-left", "rc-badge-draw" }) row.Badge.RemoveFromClassList(c);
                row.Badge.AddToClassList(r.Result == RecordResult.Win ? "rc-badge-win" : r.Result == RecordResult.Loss ? "rc-badge-loss"
                                         : r.Result == RecordResult.Left ? "rc-badge-left" : "rc-badge-draw");
                bool sword = r.Mode == GameModes.SwordFight.Key;
                row.Dot.EnableInClassList("cx-dot-pr", !sword);
                row.Dot.EnableInClassList("cx-dot-sf", sword);
                row.Mode.text = Loc.T(RecordText.ModeName(r.Mode));
                SetIcon(row.Icon, r.Piece, 0);
                row.Piece.text = Loc.T(ChessPieces.Name(r.Piece));
                row.Main.text = RecordText.Headline(r);
                row.Sub.text = RecordText.Sub(r);
                row.Size.text = RecordText.Size(r);
                Show(row.Ranked, r.Ranked);
                row.When.text = RecordText.When(r.When, now, offset);
            }
            Show(rcEmpty, shown.Count == 0);
            Show(rcEmptySub, shown.Count == 0);
        }
    }
}

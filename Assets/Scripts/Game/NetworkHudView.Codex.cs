using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 기물 도감 (R736, 2026-11-21; since R1135, 2026-12-23, in JY's layout and the lobby's own materials). The picked piece stands
    // on the page's stand - for 소드 파이트 with its own sword - over the six of them, and a drag turns it. On the right its name
    // and where it plays, the mode, the clip of the skill under the pointer beside the piece's numbers, its skills in that mode
    // and this player's matches with it. A piece that does not play the mode wanted shows the one it does; the next piece goes
    // back to the wanted one.
    public sealed partial class NetworkHudView
    {
        // In the chess value order.
        static readonly PieceKind[] CodexOrder = { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King };
        const int SkillCards = 4;

        sealed class SkillCard
        {
            public Button Root;
            public VisualElement Logo;
            public Label Key, Name, Chip, Line;
            public CodexSkillMedia.Clip Clip;
        }

        int codexAt, codexTeam, codexMode, codexWanted;   // team: 0 백, 1 흑; mode: 0 폰 러쉬, 1 소드 파이트
        readonly List<(Button button, VisualElement picture)> codexItems = new List<(Button, VisualElement)>();
        readonly SkillCard[] cxCards = new SkillCard[SkillCards];
        readonly List<(VisualElement fill, Label value)> cxBars = new List<(VisualElement, Label)>();
        Button codexWhite, codexBlack, cxRush, cxSword;
        Label cxName, cxWhere, cxImmune, cxClipName, cxRecord;
        VisualElement cxRight;
        UnityEngine.UIElements.Image cxClip;
        SkillCard cxPlaying;
        float cxClipSince;
        // QA 13: the skills' view, what it scrolls and the bar's thumb; how far it is scrolled (px)
        VisualElement cxView, cxBody, cxThumb;
        float cxScroll;

        public PieceKind CodexKind => CodexOrder[codexAt];
        public int CodexTeam => codexTeam;

        Vector3 CodexStand() => StandAt(318f, 484f, 137f);

        void BuildCodex()
        {
            // The stage shows through; a drag across it turns the piece.
            Turnable(Element("cx-stage", codexPage, PickingMode.Position));
            Text(Loc.T("드래그해서 돌려 보기"), "cx-hint", codexPage);
            var seg = Element("pg-seg cx-team", codexPage);
            codexWhite = Pressable(Loc.T("백"), "pg-pick cx-team-pick", seg, () => SetCodexTeam(0));
            codexBlack = Pressable(Loc.T("흑"), "pg-pick cx-team-pick", seg, () => SetCodexTeam(1));

            var strip = Element("cx-strip", codexPage);
            for (int i = 0; i < CodexOrder.Length; i++)
            {
                int index = i;
                var button = Pressable("", "pg-card cx-item", strip, () => PickCodex(index));
                var picture = Element("cx-item-art", button);
                Text(Loc.T(ChessPieces.Name(CodexOrder[i])), "cx-item-name", button);
                codexItems.Add((button, picture));
            }

            cxRight = Element("cx-right", codexPage);
            var head = Element("row cx-head", cxRight);
            cxName = Text("", "pg-title cx-name", head);
            var chips = Element("cx-chips", head);
            cxWhere = Text("", "pg-chip cx-chip-first", chips);
            cxImmune = Text(Loc.T("눌림 · 비틀거림 면역"), "pg-chip", chips);
            Element("cx-grow", head);
            var modes = Element("pg-seg", head);
            // What does not fit beside the name (Russian) stands on a line of its own under it.
            EventCallback<GeometryChangedEvent> fit = _ =>
                cxRight.EnableInClassList("cx-two", cxName.layout.width + chips.layout.width + modes.layout.width + 10f > head.layout.width);
            foreach (var part in new VisualElement[] { head, cxName, chips, modes }) part.RegisterCallback(fit);
            cxRush = Pressable(Loc.T("폰 러쉬"), "pg-pick", modes, () => SetCodexMode(0));
            cxSword = Pressable(Loc.T("소드 파이트"), "pg-pick", modes, () => SetCodexMode(1));
            Element("pg-rule cx-rule", cxRight);

            var top = Element("cx-top", cxRight);
            var film = Element("cx-film", top);
            cxClip = ClipView(film, () => cxPlaying?.Clip);
            cxClipName = Text("", "cx-film-name", film);
            var stats = Element("cx-stats", top);
            foreach (var label in new[] { Loc.T("무게"), Loc.T("이동"), Loc.T("오르기") })
            {
                var stat = Element("cx-stat", stats);
                var words = Element("cx-stat-words", stat);
                Text(label, "cx-stat-label", words);
                var value = Text("", "cx-stat-value", words);
                var fill = Element("cx-stat-fill", Element("cx-stat-track", stat));
                cxBars.Add((fill, value));
            }

            // QA 13 (2026-12-09: "기물 도감의 설명 텍스트들이 길면 하단이 잘림. 스크롤 도입 필요"): the skills sit in a view the mouse
            // wheel scrolls when they do not fit. Plain VisualElements, as the settings window's own scroller (no ScrollView: the
            // HUD has no theme, HANDOFF §4 rule 6).
            cxView = Element("cx-scroll", cxRight, PickingMode.Position);
            cxBody = Element("cx-scroll-body", cxView);
            cxThumb = Element("cx-scroll-thumb", Element("cx-scroll-bar", cxView));
            cxView.RegisterCallback<WheelEvent>(e => { CodexScrollTo(cxScroll + Mathf.Sign(e.delta.y) * 48f); e.StopPropagation(); });
            cxView.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));
            cxBody.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));
            for (int i = 0; i < SkillCards; i++)
            {
                var card = cxCards[i] = new SkillCard();
                card.Root = Pressable("", "fb fb-card cx-skill", cxBody, () => PlaySkill(card));
                card.Logo = Element("cx-logo", card.Root);
                var texts = Element("cx-skill-texts", card.Root);
                var first = Element("row cx-skill-first", texts);
                card.Key = Text("", "a-cap cx-key", first);
                card.Name = Text("", "cx-skill-name", first);
                card.Chip = Text(Loc.T("궁극기"), "pg-chip cx-skill-chip", first);
                card.Line = Text("", "cx-skill-line", texts);
                card.Root.RegisterCallback<PointerEnterEvent>(_ => PlaySkill(card));
            }

            var record = Pressable("", "fb fb-wood cx-record", cxRight, () => SetTab(LobbyTab.Record));
            cxRecord = Text("", "cx-record-text", record);
            // R802 (user: "줄이 넘어가서 보기 안좋아 그냥 내 기록, 자세히 보기만 해"): short words that fit one line
            Text(Loc.T("자세히 보기"), "cx-record-go", record);
            Element("cx-record-next", record).Add(new MenuMarks.IconMark(MenuMarks.Icon.Next));
            BackButton(codexPage);
        }

        static bool PlaysRush(PieceKind kind) => kind == PieceKind.Pawn || PawnRushPromotion.Pieces.Contains(kind);
        static bool PlaysSword(PieceKind kind) => SwordMatchRules.Pickable.Contains(kind);

        // The page's piece and team, as a press on its card and 백 / 흑 would choose them.
        public void SelectCodex(PieceKind kind, int team)
        {
            codexTeam = team == 1 ? 1 : 0;
            PickCodex(Array.IndexOf(CodexOrder, kind));
        }

        void PickCodex(int index)
        {
            if (index < 0 || index >= CodexOrder.Length) return;
            codexAt = index;
            ShowCodex();
        }

        void SetCodexTeam(int team)
        {
            codexTeam = team == 1 ? 1 : 0;
            ShowCodex();
        }

        public void SetCodexMode(int mode)
        {
            codexWanted = mode == 1 ? 1 : 0;
            ShowCodex();
        }

        void ShowCodex()
        {
            RefreshCodex();
            if (Tab == LobbyTab.Codex) SetStage();
        }

        // ← → the piece before and after.
        void CodexKeys()
        {
            int by = LegacyKeys.Down(KeyCode.RightArrow) ? 1 : LegacyKeys.Down(KeyCode.LeftArrow) ? -1 : 0;
            if (by == 0) return;
            MenuSound.Play(MenuSound.Kind.Piece);
            PickCodex((codexAt + by + CodexOrder.Length) % CodexOrder.Length);
        }

        void RefreshCodex()
        {
            if (codexPage == null) return;
            var kind = CodexKind;
            bool rush = PlaysRush(kind), sword = PlaysSword(kind);
            codexMode = codexWanted == 1 ? sword ? 1 : 0 : rush ? 0 : 1;
            for (int i = 0; i < codexItems.Count; i++)
            {
                Lit(codexItems[i].button, i == codexAt);
                GoodsPictures.PutPiece(codexItems[i].picture, CodexOrder[i], codexTeam);
            }
            Lit(codexWhite, codexTeam == 0);
            Lit(codexBlack, codexTeam == 1);
            Lit(cxRush, codexMode == 0);
            Lit(cxSword, codexMode == 1);
            Enable(cxRush, rush);
            Enable(cxSword, sword);

            var stats = ChessPieces.Stats(kind);
            cxName.text = Loc.T(ChessPieces.Name(kind));
            cxWhere.text = kind == PieceKind.Pawn ? Loc.T("폰 러쉬 시작 기물") : rush && sword ? Loc.T("두 모드") : sword ? Loc.T("소드 파이트 전용") : Loc.T("폰 러쉬 전용");
            Show(cxImmune, stats.StatusImmune);
            Bar(0, stats.Weight, 3f);
            Bar(1, stats.Move, 1f);
            Bar(2, stats.Climb, 1f);

            int n = 0;
            if (codexMode == 0)
            {
                // R997: the game's default loadout (PawnRushPromotion.DefaultRows); without it, the older names.
                var rows = PawnRushPromotion.DefaultRows?.Invoke(kind);
                if (rows == null || rows.Length == 0)
                    rows = new[] { ("F", PawnRushPromotion.SkillName(kind), PawnRushPromotion.SkillLine(kind)) };
                var files = PawnRushPromotion.DefaultFiles?.Invoke(kind);
                for (int i = 0; i < rows.Length; i++)
                {
                    string file = files != null && i < files.Length ? files[i] : null;
                    Skill(n++, rows[i].Item1, rows[i].Item2, rows[i].Item3, CodexSkillMedia.PawnRushIcon(file), CodexSkillMedia.PawnRushClip(file));
                }
            }
            else
            {
                Skill(n++, "F", SwordSkillNames.Skill(kind), SwordSkillNames.SkillLine(kind), CodexSkillMedia.SwordIcon(kind, false, codexTeam), CodexSkillMedia.SwordClip(kind, false));
                Skill(n++, "E", SwordSkillNames.Edge(kind), SwordSkillNames.EdgeLine(kind), CodexSkillMedia.SwordIcon(kind, true, codexTeam), CodexSkillMedia.SwordClip(kind, true));
                var ult = SwordSkillNames.Ultimate?.Invoke(kind) ?? default;
                if (!string.IsNullOrEmpty(ult.name))
                    Skill(n++, "Q", ult.name, SwordSkillNames.UltimateLine(kind), CodexSkillMedia.PawnRushIcon(ult.file), null);
            }
            for (int i = 0; i < SkillCards; i++) Show(cxCards[i].Root, i < n);
            cxPlaying = null;
            for (int i = 0; i < n && cxPlaying == null; i++) if (cxCards[i].Clip != null) PlaySkill(cxCards[i]);
            if (cxPlaying == null) PlaySkill(null);
            // Without a clip to show, the numbers go in a row and the skills get the room.
            cxRight.EnableInClassList("cx-noclip", cxPlaying == null);
            cxRight.EnableInClassList("cx-many", n > (cxPlaying == null ? 3 : 2));
            cxScroll = 0f;   // QA 13: a new piece starts at its top
            CodexScrollTo(0f);

            var book = MatchRecords.Book;
            int games = book.PieceGames[(int)kind], wins = book.PieceWins[(int)kind];
            cxRecord.text = games > 0 ? Loc.F("내 기록 · <color=#E2B866>{0}판 {1}승</color>", games, wins) : Loc.T("내 기록");
        }

        void Skill(int at, string key, string name, string line, Texture2D logo, CodexSkillMedia.Clip clip)
        {
            if (at >= SkillCards) return;
            var card = cxCards[at];
            card.Key.text = key;
            card.Name.text = Loc.T(name);
            card.Line.text = Loc.T(line);
            card.Clip = clip;
            Show(card.Chip, key == "Q");
            // R1110: the skill's logo
            card.Logo.style.backgroundImage = logo != null ? new StyleBackground(logo) : new StyleBackground(StyleKeyword.None);
            Show(card.Logo, logo != null);
        }

        // The skill whose clip runs beside the numbers: the one under the pointer, or pressed.
        void PlaySkill(SkillCard card)
        {
            if (card != null && (card.Clip == null || card == cxPlaying)) return;
            cxPlaying = card;
            cxClipSince = Time.realtimeSinceStartup;
            foreach (var each in cxCards) each.Root.EnableInClassList("cx-skill-on", card != null && each == card);
            if (card != null) cxClipName.text = card.Name.text;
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
                if (Tab != LobbyTab.Codex) return;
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

        void CodexScrollTo(float to)
        {
            if (cxView == null || cxBody == null) return;
            float viewH = cxView.resolvedStyle.height, bodyH = cxBody.resolvedStyle.height;
            if (float.IsNaN(viewH) || float.IsNaN(bodyH)) return;
            float max = Mathf.Max(0f, bodyH - viewH);
            cxScroll = Mathf.Clamp(to, 0f, max);
            cxBody.style.top = -cxScroll;
            bool scrolls = max > .5f;
            var bar = cxThumb.parent;
            bar.style.display = scrolls ? DisplayStyle.Flex : DisplayStyle.None;
            cxView.EnableInClassList("cx-scrolls", scrolls);
            if (!scrolls) return;
            float share = Mathf.Clamp01(viewH / bodyH);
            cxThumb.style.height = Length.Percent(share * 100f);
            cxThumb.style.top = Length.Percent((1f - share) * (cxScroll / max) * 100f);
        }
    }
}

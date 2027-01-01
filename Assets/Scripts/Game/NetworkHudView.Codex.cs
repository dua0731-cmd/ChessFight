using System;
using System.Collections.Generic;
using System.Linq;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // 기물 도감 (R736, 2026-11-21; since R1135, 2026-12-23, in JY's layout and the lobby's own materials). The picked piece stands
    // on the page's stand - for 소드 파이트 with the sword skin worn for it in 꾸미기, else its own sword - over the six of them, and a drag turns it.
    // R1135 ⑤ (the user, 2026-12-23: "오른쪽에는 스킬만 표시"): on the right its name, its modes and its skills, nothing else. A press
    // on a skill, its key (F · E · Q, in 소드 파이트 the right click too) or a click on the piece itself has it do that skill right there on its stand, in the game's own
    // body and effects (SkillTheatre; "동영상 말고 3d로"): the camera leaves the stand, goes with it and comes back. A click on the piece
    // takes the next one each time; while it goes on a drag looks at it from another side and the wheel goes nearer or
    // further. A mode the piece does not play has no button; the next piece goes back to the mode wanted.
    public sealed partial class NetworkHudView
    {
        // In the chess value order.
        static readonly PieceKind[] CodexOrder = { PieceKind.Pawn, PieceKind.Rook, PieceKind.Knight, PieceKind.Bishop, PieceKind.Queen, PieceKind.King };
        const int SkillCards = 4;

        sealed class SkillCard
        {
            public Button Root;
            public LeanPicture Picture;
            public Label Key, Name, Chip, Line;
            public KeyCode Press;    // the key that has it done
            public string Plays;     // what the show is asked for (ISkillShow.Play)
        }

        int codexAt, codexTeam, codexMode, codexWanted;   // team: 0 백, 1 흑; mode: 0 폰 러쉬, 1 소드 파이트
        readonly List<(Button button, VisualElement picture)> codexItems = new List<(Button, VisualElement)>();
        readonly SkillCard[] cxCards = new SkillCard[SkillCards];
        Button codexWhite, codexBlack, cxRush, cxSword;
        Label cxName;
        VisualElement cxRight;
        // R1135 ⑤: the skill shown on the left, and the card it came from; what a click on the piece takes next.
        ISkillShow skillShow;
        SkillCard cxPlaying;
        int cxCount, cxNext;
        // QA 13: the skills' view, what it scrolls and the bar's thumb; how far it is scrolled (px)
        VisualElement cxView, cxBody, cxThumb;
        float cxScroll;

        public PieceKind CodexKind => CodexOrder[codexAt];
        public int CodexTeam => codexTeam;

        Vector3 CodexStand() => StandAt(318f, 484f, 137f);

        // Where the pieces of a skill keep to: left of the skills, between 백 / 흑 and the six pieces.
        Rect CodexSpace()
        {
            Vector3 low = StandAt(40f, 520f, 1f), high = StandAt(608f, 96f, 1f);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        void BuildCodex()
        {
            // The stage shows through; a drag across it turns the piece, a click has it do its next skill.
            var stage = Element("cx-stage", codexPage, PickingMode.Position);
            Turnable(stage, PlayNext, TurnShow);
            stage.RegisterCallback<WheelEvent>(e =>
            {
                if (skillShow == null || !skillShow.Playing) return;
                skillShow.Zoom(e.delta.y > 0f ? 1.1f : 1f / 1.1f);
                e.StopPropagation();
            });
            stage.schedule.Execute(StepShow).Every(50);
            Text(Loc.T("드래그하면 돌아가고, 클릭하면 스킬을 보여 줍니다"), "cx-hint", codexPage);
            var seg = Element("pg-seg cx-team", codexPage);
            codexWhite = Pressable(Loc.T("백"), "pg-pick cx-team-pick", seg, () => SetCodexTeam(0));
            codexBlack = Pressable(Loc.T("흑"), "pg-pick cx-team-pick", seg, () => SetCodexTeam(1));

            var strip = Element("cx-strip", codexPage);
            for (int i = 0; i < CodexOrder.Length; i++)
            {
                int index = i;
                var button = Pressable("", i % 2 == 0 ? "pg-card cx-item" : "pg-card cx-item cx-item-dark", strip, () => PickCodex(index));
                var picture = Element("cx-item-art", button);
                Text(Loc.T(ChessPieces.Name(CodexOrder[i])), "cx-item-name", button);
                codexItems.Add((button, picture));
            }

            cxRight = Element("cx-right", codexPage);
            var head = Element("row cx-head", cxRight);
            cxName = Text("", "pg-title cx-name", head);
            Element("cx-grow", head);
            var modes = Element("pg-seg", head);
            cxRush = Pressable(Loc.T("폰 러쉬"), "pg-pick", modes, () => SetCodexMode(0));
            cxSword = Pressable(Loc.T("소드 파이트"), "pg-pick", modes, () => SetCodexMode(1));
            Element("pg-rule cx-rule", cxRight);

            // QA 13 (2026-12-09: "기물 도감의 설명 텍스트들이 길면 하단이 잘림. 스크롤 도입 필요"): the skills sit in a view the mouse
            // wheel scrolls when they do not fit. Plain VisualElements, as the settings window's own scroller (no ScrollView: the
            // HUD has no theme, HANDOFF §4 rule 6).
            cxView = Element("cx-scroll", cxRight, PickingMode.Position);
            cxBody = Element("cx-scroll-body", cxView);
            cxThumb = Element("cx-scroll-thumb", Element("cx-scroll-bar", cxView));
            cxView.RegisterCallback<WheelEvent>(e => { CodexScrollTo(cxScroll + Mathf.Sign(e.delta.y) * 48f); e.StopPropagation(); });
            PadFocus.Scroller(cxView, by => CodexScrollTo(cxScroll + by));   // R1237
            cxView.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));
            cxBody.RegisterCallback<GeometryChangedEvent>(_ => CodexScrollTo(cxScroll));
            for (int i = 0; i < SkillCards; i++)
            {
                var card = cxCards[i] = new SkillCard();
                card.Root = Pressable("", "fb fb-card cx-skill", cxBody, () => PlaySkill(card));
                // R1158 (the user, 2026-12-24: "버튼 UI랑 헷갈리지 않게"): the picture fills the card's left end, with no frame or
                // corners of its own. A cream tile standing on the card looked like the picked buttons (.pg-on).
                card.Picture = new LeanPicture();
                card.Picture.AddToClassList("cx-logo");
                card.Root.Add(card.Picture);
                var texts = Element("cx-skill-texts", card.Root);
                var first = Element("row cx-skill-first", texts);
                card.Key = Text("", "a-cap cx-key", first);
                card.Name = Text("", "cx-skill-name", first);
                card.Chip = Text(Loc.T("궁극기"), "pg-chip cx-skill-chip", first);
                card.Line = Text("", "cx-skill-line", texts);
            }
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

        // ← → the piece before and after; F · E · the right click · Q its skills.
        void CodexKeys()
        {
            for (int i = 0; i < cxCount; i++)
                if (LegacyKeys.Down(cxCards[i].Press)) { MenuSound.Play(MenuSound.Kind.Confirm); PlaySkill(cxCards[i]); return; }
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
            Show(cxRush, rush);
            Show(cxSword, sword);
            cxName.text = Loc.T(ChessPieces.Name(kind));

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
                    if (KeyOf(rows[i].Item1) == KeyCode.None) continue;   // R1135 ⑤: skills only (the rook's "+", how fast it climbs, is none)
                    string file = files != null && i < files.Length ? files[i] : null;
                    Skill(n++, rows[i].Item1, rows[i].Item2, rows[i].Item3, CodexSkillMedia.PawnRushArt(file, codexTeam, out bool framed), framed);
                }
            }
            else
            {
                // Its three skills in the order of their keys (R1229: the king's edge skill is the right click, his third E), then Q.
                for (int i = 0; i < SwordSkillNames.Keys.Length; i++)
                {
                    var slot = SwordSkillNames.Slot(kind, i);
                    Skill(n++, SwordSkillNames.Keys[i], SwordSkillNames.Name(kind, slot), SwordSkillNames.Line(kind, slot), CodexSkillMedia.SwordIcon(kind, slot, codexTeam), true,
                          slot == SwordSlot.Third ? "T" : slot == SwordSlot.Edge ? "E" : "F");
                }
                var ult = SwordSkillNames.Ultimate?.Invoke(kind) ?? default;
                if (!string.IsNullOrEmpty(ult.name))
                {
                    // R1163: Sword Fight's own picture; Pawn Rush's of the same ultimate without one.
                    bool framed = true;
                    var art = CodexSkillMedia.SwordUltIcon(kind, codexTeam);
                    if (art == null) art = CodexSkillMedia.PawnRushArt(ult.file, codexTeam, out framed);
                    Skill(n++, "Q", ult.name, SwordSkillNames.UltimateLine(kind), art, framed);
                }
            }
            for (int i = 0; i < SkillCards; i++) Show(cxCards[i].Root, i < n);
            cxCount = Mathf.Min(n, SkillCards);
            cxNext = 0;
            StopShow();   // another piece, team or mode: the one doing its skill is not the one picked any more
            cxScroll = 0f;   // QA 13: a new piece starts at its top
            CodexScrollTo(0f);
        }

        // plays: what the show is asked for, the key itself without it.
        void Skill(int at, string key, string name, string line, Texture2D logo, bool framed, string plays = null)
        {
            if (at >= SkillCards) return;
            var card = cxCards[at];
            card.Press = KeyOf(key);
            card.Plays = plays ?? key;
            card.Key.text = key == SwordSkillNames.RightClick ? Loc.T(key) : key;
            card.Name.text = Loc.T(name);
            card.Line.text = Loc.T(line);
            Show(card.Chip, key == "Q");
            // R1110: the skill's logo; one drawn with a frame is shown a little larger, its frame outside the card's edge
            card.Picture.Zoom = framed ? 1.16f : 1f;
            card.Picture.Picture = logo;
            Show(card.Picture, logo != null);
        }

        static KeyCode KeyOf(string key) => key switch { "F" => KeyCode.F, "E" => KeyCode.E, "Q" => KeyCode.Q, "R" => KeyCode.R, SwordSkillNames.RightClick => KeyCode.Mouse1, _ => KeyCode.None };

        // The piece does this skill (R1135 ⑤).
        void PlaySkill(SkillCard card)
        {
            int at = Array.IndexOf(cxCards, card);
            if (card == null || at < 0 || at >= cxCount) return;
            if (skillShow == null) skillShow = SkillTheatre.Open?.Invoke(CodexSpace);
            if (skillShow == null) return;
            cxPlaying = card;
            cxNext = (at + 1) % cxCount;
            foreach (var each in cxCards) each.Root.EnableInClassList("cx-skill-on", each == card);
            skillShow.Play(CodexKind, codexTeam, codexMode == 1, card.Plays);
        }

        void PlayNext()
        {
            if (cxCount == 0) return;
            MenuSound.Play(MenuSound.Kind.Confirm);
            PlaySkill(cxCards[Mathf.Clamp(cxNext, 0, cxCount - 1)]);
        }

        // A drag while it goes on looks at it from another side; else it turns the piece on its stand.
        bool TurnShow(Vector2 by)
        {
            if (skillShow == null || !skillShow.Playing) return false;
            skillShow.Turn(by.x * .35f, by.y * .3f);
            return true;
        }

        // The piece is back on its stand: its card is let go.
        void StepShow()
        {
            if (cxPlaying != null && (skillShow == null || !skillShow.Playing)) StopShow();
        }

        void StopShow()
        {
            if (skillShow != null && skillShow.Playing) skillShow.Stop();
            cxPlaying = null;
            foreach (var each in cxCards) each?.Root.RemoveFromClassList("cx-skill-on");
        }

        // The page is left (another tab, the way into a match, the lobby gone): nothing of it stays.
        void CloseShow()
        {
            StopShow();
            skillShow?.Dispose();
            skillShow = null;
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

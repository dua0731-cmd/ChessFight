using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1148 (2026-12-23, the user on the mock-ups of the screens after a match is found: "8번 적용"): the loading screen of a
    // player on the way back into the match they left (R538). It showed the finished course reveal in Pawn Rush and the old
    // study with its two rosters in Sword Fight; now both show one screen in the hall's look - who is playing, our side on
    // the left with this PC's own row cream, a tip, and the loading line at the foot. A match whose mode has neither a
    // course reveal nor a piece pick loads behind it too, under a plain title.
    public sealed partial class LoadingScreenView
    {
        const float BackTop = 124f, BackWide = 588f, BackHead = 50f, BackRow = 82f, BackGap = 8f, BackFoot = 584f;
        static readonly float[] BackLeft = { 40f, 652f };

        sealed class BackLine
        {
            public VisualElement Root, Well, Icon;
            public Label Name, Piece, State;
            public string FigureKey = "", Fitted;
            public int Fits;
        }

        VisualElement back, backBox, backTip;
        Label backName, backSize, backTipTitle, backTipText;
        readonly VisualElement[] backHeads = new VisualElement[2];
        readonly Label[] backTeams = new Label[2], backColors = new Label[2];
        readonly List<BackLine>[] backLines = { new List<BackLine>(), new List<BackLine>() };
        readonly List<int> backUs = new List<int>(), backThem = new List<int>();
        LoadLine backLoad;
        int backTipShown = -1;

        // This load has no screens of its own to play: a player coming back, or a mode without any.
        bool BackUp => !State.Matching && State.Reveal >= 0f && (State.Returning || !State.SwordPick && !(reveal != null && State.CourseKnown));

        void BuildBack(string mode)
        {
            back = RLayer(screen);
            back.name = "load-back";
            back.style.display = DisplayStyle.None;
            HallBehind(back);
            backBox = RBox(back, 0f, 0f, StageWide, StageTall);
            backBox.style.transformOrigin = new TransformOrigin(0f, 0f);
            var head = HallHead(backBox, 40f, 24f, mode, "", 36f, out backSize);
            backName = TitleOf(head);

            for (int side = 0; side < 2; side++)
            {
                var plate = backHeads[side] = RBox(backBox, BackLeft[side], BackTop, BackWide, BackHead);
                backTeams[side] = Bold(Left(RLabel(plate, "", 19f, HallWhite, false)));
                RPlace(backTeams[side], 16f, 0f, 330f, BackHead);
                backColors[side] = Bold(Right(RLabel(plate, "", 14f, HallSoft, false)));
                RPlace(backColors[side], BackWide - 236f, 0f, 220f, BackHead);
                for (int i = 0; i < LoadingStudio.PerTeam; i++) backLines[side].Add(BuildBackLine());
            }

            backTip = new VisualElement { pickingMode = PickingMode.Ignore };
            backTip.style.flexDirection = FlexDirection.Row;
            backTip.style.alignItems = Align.Center;
            backBox.Add(backTip);
            RPlace(backTip, 40f, 594f, 1200f, 24f);
            backTipTitle = Word(backTip, "", HallGoldText);
            backTipTitle.style.marginRight = 12f;
            backTipText = Word(backTip, "", HallSoft);
            backTipText.style.unityFontStyleAndWeight = FontStyle.Normal;
            backLoad = BuildLoadLine(backBox);
        }

        BackLine BuildBackLine()
        {
            var line = new BackLine { Root = RBox(backBox, 0f, 0f, BackWide, BackRow) };
            line.Well = RBox(line.Root, 0f, 0f, 54f, 54f);
            line.Well.style.backgroundColor = HallWell;
            line.Icon = RLayer(line.Well);
            line.Name = Bold(Left(RLabel(line.Root, "", 19f, HallWhite, false)));
            line.Name.style.overflow = Overflow.Hidden;
            line.Name.style.textOverflow = TextOverflow.Ellipsis;
            line.Piece = Left(RLabel(line.Root, "", 14f, HallPale, false));
            line.State = Bold(Right(RLabel(line.Root, "", 15f, HallPale, false)));
            return line;
        }

        void SyncBack()
        {
            if (back == null) return;
            bool on = BackUp;
            Shown(back, on);
            if (!on) return;
            FitBox(backBox);
            Sides(backUs, backThem);
            Say(backName, State.Returning ? Loc.T("경기로 돌아가는 중") : Loc.T("경기장을 불러오는 중"));
            Say(backSize, Loc.F("{0} 대 {1}", backUs.Count, backThem.Count));

            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? backUs : backThem;
                int team = side == 0 ? MyTeam() : 1 - MyTeam(), n = Mathf.Min(list.Count, LoadingStudio.PerTeam);
                // the side's own colour, as its pieces have
                backHeads[side].style.backgroundColor = team == 0 ? new Color(238 / 255f, 224 / 255f, 198 / 255f, .96f) : new Color(14 / 255f, 9 / 255f, 6 / 255f, .92f);
                backTeams[side].style.color = team == 0 ? HallInk : HallWhite;
                backColors[side].style.color = team == 0 ? HallInkSoft : HallSoft;
                string color = team == 0 ? Loc.T("백팀") : Loc.T("흑팀");
                Say(backTeams[side], State.Me < 0 ? color : side == 0 ? Loc.T("우리 팀") : Loc.T("상대 팀"));
                Say(backColors[side], State.Me < 0 ? "" : color);

                float top = BackTop + BackHead + BackGap, tall = Mathf.Min(BackRow, (BackFoot - top - BackGap * (n - 1)) / Mathf.Max(1, n));
                for (int k = 0; k < backLines[side].Count; k++)
                {
                    var line = backLines[side][k];
                    Shown(line.Root, k < n);
                    if (k < n) SyncBackLine(line, list[k], team, BackLeft[side], top + k * (tall + BackGap), tall);
                }
            }

            backLoad.Set(State.Step, State.Percent);
            Shown(backTip, tips.Length > 0);
            if (tips.Length > 0 && backTipShown != Mathf.Max(0, tipIndex))
            {
                backTipShown = Mathf.Max(0, tipIndex);
                Say(backTipTitle, tips[backTipShown].Title);
                Say(backTipText, tips[backTipShown].Text);
                backTipText.style.fontSize = 15f;
            }
            // (another language's tip on the one line too)
            if (tips.Length > 0 && backTipText.layout.width > 0f && backTipTitle.layout.width > 0f)
                Fit(backTipText, backTipText.text, 15f, 1180f - backTipTitle.layout.width, 11f);
        }

        void SyncBackLine(BackLine line, int entry, int team, float x, float y, float tall)
        {
            bool me = entry == State.Me, ready = entry < State.Ready.Count && State.Ready[entry];
            RPlace(line.Root, x, y, BackWide, tall);
            line.Root.style.backgroundColor = me ? HallCream : new Color(HallWalnut.r, HallWalnut.g, HallWalnut.b, .94f);
            float well = Mathf.Min(54f, tall - 12f), left = 14f + well + 14f;
            RPlace(line.Well, 14f, (tall - well) / 2f, well, well);

            var piece = entry < State.Picks.Count ? PickOf(entry) : PieceKind.Pawn;
            string figure = piece + (team == 0 ? "_White" : "_Black");
            if (line.FigureKey != figure)
            {
                line.FigureKey = figure;
                var icon = Icon(figure);
                line.Icon.style.backgroundImage = icon != null ? new StyleBackground(icon) : new StyleBackground(StyleKeyword.None);
                line.Icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            // a mode played with one's own piece says which under the name
            bool named = piece != PieceKind.Pawn;
            Shown(line.Piece, named);
            if (named) Say(line.Piece, Loc.T(ChessPieces.Name(piece)));
            RPlace(line.Name, left, named ? tall / 2f - 25f : 0f, BackWide - left - 190f, named ? 27f : tall);
            RPlace(line.Piece, left, tall / 2f + 3f, 260f, 20f);
            RPlace(line.State, BackWide - 196f, 0f, 180f, tall);
            string name = entry < State.Names.Count ? State.Names[entry] : "";
            if (line.Fitted != name) { line.Fitted = name; line.Fits = 0; line.Name.text = name; }
            if (line.Fits < FitFrames && line.Name.panel != null && line.Name.resolvedStyle.fontSize > 1f)
            {
                line.Fits++;
                Fit(line.Name, name, 19f, BackWide - left - 190f, 13f);
            }
            Say(line.State, ready ? Loc.T("경기 중") : Loc.T("불러오는 중"));
            line.Name.style.color = me ? HallInk : HallWhite;
            line.Piece.style.color = me ? HallInkSoft : HallPale;
            line.State.style.color = me ? HallInk : ready ? HallReady : HallPale;
        }
    }
}

using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1148 (2026-12-23, the user on the mock-ups of the screens after a match is found: "8번 적용"): the loading screen of a
    // player on the way back into the match they left (R538). It showed the finished course reveal in Pawn Rush and the old
    // study with its two rosters in Sword Fight; now both show one screen - who is playing, our side on the left with this PC's
    // own row marked, a tip, and the loading line at the foot. A match whose mode has neither a course reveal nor a piece pick
    // loads behind it too, under a plain title.
    //
    // R1185 (the user's design 8): its title, plates and rows are the leaning walnut of the screens round it.
    public sealed partial class LoadingScreenView
    {
        const float BackTop = 126f, BackWide = 588f, BackHead = 44f, BackRow = 78f, BackGap = 9f, BackFoot = 582f;
        static readonly float[] BackLeft = { 40f, 652f };

        sealed class BackLine
        {
            public VisualElement Root;
            public HexFace Face;
            public Label Name, Piece, State;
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

        void BuildBack(string mode, bool sword)
        {
            back = RLayer(screen);
            back.name = "load-back";
            back.style.display = DisplayStyle.None;
            HallBehind(back);
            backBox = RBox(back, 0f, 0f, StageWide, StageTall);
            backBox.style.transformOrigin = new TransformOrigin(0f, 0f);
            backName = WoodTitle(backBox, "").Q<Label>();
            var tag = ModeTag(backBox, sword, out backSize).Q<Label>(className: "ld-tag-mode");
            if (!string.IsNullOrEmpty(mode)) tag.text = mode;

            for (int side = 0; side < 2; side++)
            {
                var plate = backHeads[side] = Box("bk-head wn");
                backBox.Add(plate);
                RPlace(plate, BackLeft[side], BackTop, BackWide, BackHead);
                plate.Add(backTeams[side] = Headline(Text("", "bk-team")));
                plate.Add(backColors[side] = Text("", "bk-color"));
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
            var line = new BackLine { Root = Box("bk-row wn"), Face = new HexFace() };
            backBox.Add(line.Root);
            line.Root.Add(line.Face);
            line.Root.Add(line.Name = Text("", "bk-name"));
            line.Root.Add(line.Piece = Text("", "bk-piece"));
            line.Root.Add(line.State = Text("", "bk-state"));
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
                backHeads[side].EnableInClassList("bk-white", team == 0);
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
            const float Deep = 5f, Between = 14f;
            bool me = entry == State.Me, ready = entry < State.Ready.Count && State.Ready[entry];
            float face = tall - Deep, hex = Mathf.Min(50f, face - 12f), left = 26f + hex * 1.12f + Between, room = BackWide - left - 190f;
            RPlace(line.Root, x, y, BackWide, tall);
            line.Root.EnableInClassList("bk-mine", me);
            line.Root.EnableInClassList("bk-theirs", x > BackLeft[0]);
            line.Root.EnableInClassList("bk-ready", ready);
            RPlace(line.Face, 26f, (face - hex) * .5f, hex * 1.12f, hex);

            var piece = entry < State.Picks.Count ? PickOf(entry) : PieceKind.Pawn;
            line.Face.Set(Icon(piece + (team == 0 ? "_White" : "_Black")), team != 0);
            // a mode played with one's own piece says which under the name
            bool named = piece != PieceKind.Pawn;
            Shown(line.Piece, named);
            if (named) Say(line.Piece, Loc.T(ChessPieces.Name(piece)));
            RPlace(line.Name, left, named ? face * .5f - 24f : 0f, room, named ? 27f : face);
            RPlace(line.Piece, left, face * .5f + 3f, 260f, 18f);
            RPlace(line.State, BackWide - 204f, 0f, 180f, face);
            SayFit(line.Name, entry < State.Names.Count ? State.Names[entry] : "", 19f, room, 13f);
            Say(line.State, ready ? Loc.T("경기 중") : Loc.T("불러오는 중"));
        }
    }
}

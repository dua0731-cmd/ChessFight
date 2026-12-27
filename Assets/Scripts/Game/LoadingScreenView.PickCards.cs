using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1147 (2026-12-23): ② of Sword Fight's screens, the 15 seconds to choose a piece, anew in the lobby's look (R624 to
    // R645 built the one before it; it is in git). The user on three mock-ups: "소드 파이트 기물 선택은 B로 해줘", then "B로
    // 해주고 설명창은 넣지 말고 기물 간격을 넓혀". So: five leaning cards, PickGap apart, over the blurred hall; the one marked
    // opens - wider, taller, cream, its piece and name large - and nothing says what a piece does. The clock is in the
    // middle at the top, our team under the cards with what each has chosen, the one gold button at the right.
    //
    // What a press does is as it was (MarkPiece, ConfirmPiece, SwordKeys in LoadingScreenView.SwordPick.cs): 1 to 5 or a
    // press marks, the button, Space, Enter or a double press confirms; a piece a teammate holds is closed.
    //
    // ③, our team's pieces for the three seconds after, is the same cards: it follows ② at once, so it had to be of a kind.
    public sealed partial class LoadingScreenView
    {
        // The row the cards stand in, a closed card, the open one, the clear gap between two and how far they lean
        // (a part of their height).
        const float PickLeft = 40f, PickTop = 110f, PickWide = 1200f, PickGap = 36f, PickLean = .08f;
        static readonly Vector2 PickClosed = new Vector2(230f, 440f), PickOpened = new Vector2(296f, 500f);
        const float PickNameSize = 48f, PickNameClosed = 30f / PickNameSize;
        // how fast a card opens and closes (a part of the way each second, easing out)
        const float PickOpening = 15f;
        // the clock warms for the last of these
        const int PickLate = 5;
        const float MateWide = 196f, MateTall = 58f, MateGap = 10f, MateTop = 638f;

        static readonly Color PickEdge = new Color32(112, 95, 82, 255), PickOver = new Color32(60, 43, 30, 255), PickShut = new Color32(176, 160, 138, 255),
                              MateEdge = new Color32(92, 69, 48, 255), MateFace = new Color(43 / 255f, 30 / 255f, 21 / 255f, .96f);

        sealed class PickCard
        {
            public PieceKind Piece;
            public VisualElement Root, Figure;
            public RSlant Face;
            public RFrame Edge;
            public Label Number, Name, Holder;
            public string FigureKey = "";
            // 0 closed, 1 open
            public float Open;
            public bool Over;
        }

        // One of our team under the cards.
        sealed class PickMate
        {
            public VisualElement Root, Icon;
            public Label Name, State;
            public string FigureKey = "";
        }

        VisualElement pickGroup, pickTitle, pickTimer;
        Label pickClock, pickSize;
        Button pickConfirm;
        readonly List<PickCard> pickCards = new List<PickCard>();
        readonly List<PickMate> pickMates = new List<PickMate>();

        void BuildPick(VisualElement box)
        {
            pickGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            pickTitle = WoodTitle(pickGroup, Loc.T("기물 선택"));
            ModeTag(pickGroup, true, out pickSize);

            pickClock = Bold(RLabel(pickGroup, "", 46f, HallWhite, false));
            RPlace(pickClock, StageWide / 2f - 100f, 18f, 200f, 52f);
            pickClock.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 6f, color = new Color(0f, 0f, 0f, .7f) };
            var track = RBox(pickGroup, StageWide / 2f - 100f, 75f, 200f, 4f);
            track.style.backgroundColor = new Color(20 / 255f, 12 / 255f, 8 / 255f, .8f);
            pickTimer = RBox(track, 0f, 0f, 200f, 4f);
            pickTimer.style.backgroundColor = HallGold;

            for (int i = 0; i < SwordMatchRules.Pickable.Length; i++) pickCards.Add(BuildPickCard(i, SwordMatchRules.Pickable[i]));
            for (int i = 0; i < LoadingStudio.PerTeam; i++) pickMates.Add(BuildPickMate(pickGroup));

            pickConfirm = Press(Loc.T("확정"), "fb-gold", () => { if (swordMarked.HasValue) ConfirmPiece(swordMarked.Value); });
            RPlace(pickConfirm, 1020f, 642f, 220f, 54f);
            pickConfirm.style.fontSize = 21f;
            pickConfirm.style.borderTopLeftRadius = pickConfirm.style.borderTopRightRadius =
                pickConfirm.style.borderBottomLeftRadius = pickConfirm.style.borderBottomRightRadius = 3f;
            pickGroup.Add(pickConfirm);
        }

        PickCard BuildPickCard(int index, PieceKind piece)
        {
            var card = new PickCard { Piece = piece, Root = RBox(pickGroup, 0f, 0f, PickClosed.x, PickClosed.y) };
            card.Root.pickingMode = PickingMode.Position;
            PickPlate(card);
            card.Name.text = Loc.T(ChessPieces.Name(piece));
            card.Number = Bold(Left(RLabel(card.Root, (index + 1).ToString(), 17f, HallPale, false)));
            card.Root.RegisterCallback<PointerEnterEvent>(_ => card.Over = true);
            card.Root.RegisterCallback<PointerLeaveEvent>(_ => card.Over = false);
            card.Root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                MarkPiece(piece);
                if (e.clickCount >= 2) ConfirmPiece(piece);
            });
            return card;
        }

        static PickMate BuildPickMate(VisualElement parent)
        {
            var mate = new PickMate { Root = RBox(parent, 0f, MateTop, MateWide, MateTall) };
            mate.Root.style.backgroundColor = MateFace;
            mate.Root.style.borderTopWidth = mate.Root.style.borderBottomWidth = mate.Root.style.borderLeftWidth = mate.Root.style.borderRightWidth = 1f;
            Round(mate.Root, 4f);
            var well = RBox(mate.Root, 8f, 8f, 40f, 40f);
            well.style.backgroundColor = HallWell;
            Round(well, 4f);
            mate.Icon = RBox(well, 3f, 3f, 34f, 34f);
            mate.Name = Bold(Left(RLabel(mate.Root, "", 15f, HallWhite, false)));
            mate.Name.style.overflow = Overflow.Hidden;
            mate.Name.style.textOverflow = TextOverflow.Ellipsis;
            mate.State = Left(RLabel(mate.Root, "", 13f, HallPale, false));
            return mate;
        }

        static void Round(VisualElement e, float radius)
            => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;

        void SyncPick(float t, float since)
        {
            // (the title and our team's row came with ①'s last half second: LoadingScreenView.SwordFound.cs)
            pickClock.style.opacity = pickConfirm.style.opacity = pickTimer.parent.style.opacity = Ph(t, 0f, .2f);
            Say(pickSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            double left = SwordPickDraft.Left(since);
            int seconds = Mathf.CeilToInt((float)left);
            Say(pickClock, seconds.ToString());
            pickClock.style.color = seconds <= PickLate ? HallLate : HallWhite;
            pickTimer.style.width = 200f * Mathf.Clamp01((float)(left / SwordPickDraft.PickSeconds));

            var mine = PickOf(State.Me);
            if (mine != PieceKind.Pawn) { swordAsked = null; swordMarked = null; }
            for (int k = 1; k < sideUs.Count; k++)
            {
                var p = PickOf(sideUs[k]);
                // a teammate holds the piece first: the card frees for another pick
                if (swordAsked.HasValue && p == swordAsked.Value) swordAsked = null;
                if (swordMarked.HasValue && p == swordMarked.Value) swordMarked = null;
            }
            // the card that stands open: ours once we have it, the one sent, the one marked
            var open = mine != PieceKind.Pawn ? mine : swordAsked ?? swordMarked ?? PieceKind.Pawn;

            float near = 1f - Mathf.Exp(-PickOpening * Time.unscaledDeltaTime), total = PickLean * PickOpened.y;
            foreach (var card in pickCards)
            {
                float want = card.Piece == open ? 1f : 0f;
                card.Open = Mathf.Abs(want - card.Open) < .002f ? want : Mathf.Lerp(card.Open, want, near);
                total += Mathf.Lerp(PickClosed.x, PickOpened.x, card.Open) - PickLean * PickOpened.y;
            }
            float x = PickLeft + (PickWide - total - PickGap * (pickCards.Count - 1)) / 2f;
            for (int i = 0; i < pickCards.Count; i++)
            {
                var card = pickCards[i];
                LayPickCard(card, x);
                x += Mathf.Lerp(PickClosed.x, PickOpened.x, card.Open) - PickLean * PickOpened.y + PickGap;

                string holder = Holder(card.Piece);
                bool lit = card.Piece == open, off = !lit && (holder != null || mine != PieceKind.Pawn);
                card.Face.SetFill(lit ? HallCream : card.Over && !off && PickOpen ? PickOver : HallWalnut);
                card.Edge.Set(lit ? 3f : 2f, lit ? HallGoldText : PickEdge);
                card.Number.style.color = lit ? HallInkSoft : HallPale;
                card.Name.style.color = lit ? HallInk : off ? PickShut : HallWhite;
                card.Figure.style.opacity = off ? .35f : 1f;
                Say(card.Holder, holder ?? "");
                SetFigure(card.Figure, ref card.FigureKey, card.Piece, MyTeam());

                float a = .05f * i;
                card.Root.style.translate = new Translate(0f, 60f * (1f - Eo3(Ph(t, a, .3f))));
                card.Root.style.opacity = Ph(t, a, .12f);
            }

            SyncPickMates(mine, open);

            // the one button: what it does now, or what is being waited for
            bool can = mine == PieceKind.Pawn && !swordAsked.HasValue && swordMarked.HasValue, done = mine != PieceKind.Pawn;
            Say(pickConfirm, done ? Loc.T("팀원 대기 중") : swordAsked.HasValue ? Loc.T("확정 중") : Loc.T("확정"));
            Fit(pickConfirm, pickConfirm.text, 21f, 184f, 14f);
            pickConfirm.EnableInClassList("fb-gold", !done);
            pickConfirm.EnableInClassList("fb-wood", done);
            pickConfirm.SetEnabled(can || done);
            pickConfirm.pickingMode = can ? PickingMode.Position : PickingMode.Ignore;
            if (!Hiding) SwordKeys();
        }

        // ---------------------------------------------------------------- ③ our team's pieces

        VisualElement teamGroup, teamTitle;
        Label teamSize;
        LoadLine teamLoad;
        readonly List<PickCard> teamCards = new List<PickCard>();

        // The same cards once the choosing is over, one for each of our team: this PC's own open, with whose it is under the
        // piece (the F and E names the old card had went with the descriptions).
        void BuildTeam(VisualElement box)
        {
            teamGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            teamTitle = WoodTitle(teamGroup, Loc.T("우리 팀이 선택한 기물"));
            ModeTag(teamGroup, true, out teamSize);
            for (int i = 0; i < LoadingStudio.PerTeam; i++)
            {
                var card = new PickCard { Root = RBox(teamGroup, 0f, 0f, PickClosed.x, PickClosed.y) };
                PickPlate(card);
                teamCards.Add(card);
            }
            teamLoad = BuildLoadLine(teamGroup);
            var then = RLabel(teamGroup, Loc.T("모두 준비되면 화면이 열리고 경기장에서 3, 2, 1을 셉니다"), 14f, HallPale, false);
            RPlace(then, 340f, 648f, 600f, 22f);
        }

        void SyncTeam(float u)
        {
            float shown = Eo3(Ph(u, 0f, .3f));
            teamTitle.style.opacity = shown;
            teamTitle.style.translate = new Translate(-40f * (1f - shown), 0f);
            Say(teamSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            int n = Mathf.Min(sideUs.Count, teamCards.Count);
            float total = PickLean * PickOpened.y + PickGap * (n - 1);
            for (int k = 0; k < n; k++) total += (sideUs[k] == State.Me ? PickOpened.x : PickClosed.x) - PickLean * PickOpened.y;
            float x = PickLeft + (PickWide - total) / 2f;
            for (int k = 0; k < teamCards.Count; k++)
            {
                var card = teamCards[k];
                Shown(card.Root, k < n);
                if (k >= n) continue;
                int e = sideUs[k];
                bool me = e == State.Me;
                card.Open = me ? 1f : 0f;
                LayPickCard(card, x);
                x += (me ? PickOpened.x : PickClosed.x) - PickLean * PickOpened.y + PickGap;
                card.Face.SetFill(me ? HallCream : HallWalnut);
                card.Edge.Set(me ? 3f : 2f, me ? HallGoldText : PickEdge);
                card.Name.style.color = me ? HallInk : HallWhite;
                card.Holder.style.color = me ? HallInkSoft : HallPale;
                var piece = PickOf(e);
                Say(card.Name, piece != PieceKind.Pawn ? Loc.T(ChessPieces.Name(piece)) : "");
                Say(card.Holder, e < State.Names.Count ? State.Names[e] : "");
                SetFigure(card.Figure, ref card.FigureKey, piece, MyTeam());
                float a = .07f * k;
                card.Root.style.translate = new Translate(0f, 50f * (1f - Eo3(Ph(u, a, .3f))));
                card.Root.style.opacity = Ph(u, a, .12f);
            }
            teamLoad.Set(State.Step, State.Percent);
        }

        // ---------------------------------------------------------------- a card

        // What ② and ③ draw a card with: the plate, the piece, its name, who has it and the line round it.
        static void PickPlate(PickCard card)
        {
            card.Face = new RSlant(PickClosed.y * PickLean, HallWalnut);
            Fill(card.Face);
            card.Root.Add(card.Face);
            card.Figure = RBox(card.Root, 0f, 0f, 10f, 10f);
            // drawn at its open size and scaled down while closed, so opening lays no text out again
            card.Name = Headline(RLabel(card.Root, "", PickNameSize, HallWhite, false));
            card.Holder = Bold(RLabel(card.Root, "", 15f, HallPale, false));
            card.Holder.style.overflow = Overflow.Hidden;
            card.Holder.style.textOverflow = TextOverflow.Ellipsis;
            card.Edge = new RFrame(PickClosed.y * PickLean, 2f, PickEdge, 0f);
            Fill(card.Edge);
            card.Root.Add(card.Edge);
        }

        // A card at `x`, as far open as it is; everything on it goes from its closed place to its open one.
        static void LayPickCard(PickCard card, float x)
        {
            float open = card.Open, w = Mathf.Lerp(PickClosed.x, PickOpened.x, open), h = Mathf.Lerp(PickClosed.y, PickOpened.y, open), lean = h * PickLean;
            // a closed card leans less over its smaller height: moved to the middle of its place
            RPlace(card.Root, x + (PickLean * PickOpened.y - lean) / 2f, PickTop + (PickOpened.y - h) / 2f, w, h);
            card.Face.SetLean(lean);
            card.Edge.SetLean(lean);
            if (card.Number != null) RPlace(card.Number, Mathf.Lerp(52f, 58f, open), 14f, 40f, 22f);
            float figure = Mathf.Lerp(144f, 214f, open);
            RPlace(card.Figure, (w - figure) / 2f, Mathf.Lerp(116f, 104f, open), figure, figure);
            RPlace(card.Name, 0f, Mathf.Lerp(310f, 375f, open) - 30f, w, 60f);
            float size = Mathf.Lerp(PickNameClosed, 1f, open);
            card.Name.style.scale = new Scale(new Vector2(size, size));
            RPlace(card.Holder, 26f, Mathf.Lerp(336f, 412f, open), w - 52f, 22f);
        }

        void SyncPickMates(PieceKind mine, PieceKind open)
        {
            for (int k = 0; k < pickMates.Count; k++)
            {
                Shown(pickMates[k].Root, k < sideUs.Count);
                if (k < sideUs.Count) SyncPickMate(pickMates[k], k, sideUs.Count, open);
            }
        }

        // Where the k-th of our team of `n` stands in the row at the foot.
        static Rect MatePlace(int k, int n)
        {
            n = Mathf.Clamp(n, 1, LoadingStudio.PerTeam);
            float wide = Mathf.Min(MateWide, (950f - MateGap * (n - 1)) / n);
            return new Rect(PickLeft + k * (wide + MateGap), MateTop, wide, MateTall);
        }

        void SyncPickMate(PickMate mate, int k, int n, PieceKind open)
        {
            int e = sideUs[k];
            bool me = e == State.Me, bot = e < State.Bots.Count && State.Bots[e];
            var p = PickOf(e);
            var at = MatePlace(k, n);
            RPlace(mate.Root, at.x, at.y, at.width, at.height);
            RPlace(mate.Name, 59f, 9f, at.width - 70f, 20f);
            RPlace(mate.State, 59f, 29f, at.width - 70f, 18f);
            Say(mate.Name, e < State.Names.Count ? State.Names[e] : "");
            bool done = p != PieceKind.Pawn;
            Say(mate.State, done ? Loc.T("선택 완료") : bot ? Loc.T("자동") : Loc.T("고르는 중"));
            mate.State.style.color = done ? HallReady : HallPale;
            var edge = me ? HallGoldText : MateEdge;
            mate.Root.style.borderTopColor = mate.Root.style.borderBottomColor = mate.Root.style.borderLeftColor = mate.Root.style.borderRightColor = edge;
            // ours shows what we have marked before we settle on it; until there is a piece, the player's own picture stays in
            // the well (R1148: the card of ① brought it there)
            var piece = me ? open : p;
            bool figure = piece != PieceKind.Pawn;
            RPlace(mate.Icon, figure ? 3f : 0f, figure ? 3f : 0f, figure ? 34f : 40f, figure ? 34f : 40f);
            if (figure) SetFigure(mate.Icon, ref mate.FigureKey, piece, MyTeam());
            else SetFace(mate.Icon, ref mate.FigureKey, e, MyTeam());
        }
    }
}

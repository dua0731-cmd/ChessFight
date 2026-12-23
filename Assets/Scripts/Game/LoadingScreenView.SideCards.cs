using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1148 (2026-12-23, the user on the mock-ups of the screens after a match is found: "5-B, 6-A"): the players' cards of
    // both modes' first screen, "상대를 찾았습니다" - one leaning card a player, our side left of the VS and theirs right of
    // it, the first of each nearest the VS. This PC's own is cream and stands a little taller, as what is chosen does all
    // over the hall's screens; every other is walnut. What stands on a card is the mode's: Pawn Rush its 3D pawn
    // (LoadingScreenView.Versus.cs), Sword Fight the player's Steam picture (LoadingScreenView.SwordFound.cs).
    public sealed partial class LoadingScreenView
    {
        // The cards' row (stage pixels): how far they lean (a part of their height), the clear gap between two, where our
        // side ends and theirs begins, a card and this PC's own.
        const float CardsLean = .08f, CardsGap = 12f, CardsUs = 606f, CardsThem = 674f;
        const float ThinTop = 172f, ThinTall = 400f, BigTop = 154f, BigTall = 446f, BigMore = 21f, ThinMost = 176f;
        const float TeamHeadTop = 126f, CardsVsTop = 340f;

        sealed class SideCard
        {
            public VisualElement Root, Inside, Picture;
            public RSlant Plate;
            public RFrame Edge;
            public Label Name, Tag;
            public Rect Place, PictureAt;
            public float NameTop;
            public bool Me;
            // the name's size as fitted, and how wide it is at a size of 1
            public float NameSize, NameWide;
            string fitted;
            int fits;

            public void Lay(Rect at, float lean)
            {
                RPlace(Root, at.x, at.y, at.width, at.height);
                Plate.SetLean(lean);
                Edge.SetLean(lean);
            }

            // How far the card's middle is off its box's middle at height y.
            public float Slant(float y) => CardsLean * Place.height * (.5f - y / Place.height);

            public void Say(string name, float size)
            {
                name = name ?? "";
                if (fitted == name && fits >= FitFrames) return;
                if (fitted != name) { fitted = name; fits = 0; Name.text = name; }
                float at = Name.resolvedStyle.fontSize;
                if (Name.panel == null || !(at > 1f)) return;
                // (the first frames still measure the face it had before its style came in)
                fits++;
                Fit(Name, name, size, Place.width - CardsLean * Place.height - 8f, 11f);
                NameSize = Name.style.fontSize.value.value;
                NameWide = Name.MeasureTextSize(name, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x / at;
            }
        }

        const int FitFrames = 6;

        static SideCard BuildSideCard(VisualElement parent)
        {
            var card = new SideCard { Root = RBox(parent, 0f, 0f, 10f, 10f) };
            card.Plate = new RSlant(0f, HallWalnut);
            Fill(card.Plate);
            card.Root.Add(card.Plate);
            card.Edge = new RFrame(0f, 2f, PickEdge, 0f);
            Fill(card.Edge);
            card.Root.Add(card.Edge);
            card.Inside = RLayer(card.Root);
            card.Picture = RBox(card.Inside, 0f, 0f, 10f, 10f);
            card.Name = Bold(RLabel(card.Inside, "", 19f, HallWhite, false));
            card.Name.style.overflow = Overflow.Hidden;
            card.Name.style.textOverflow = TextOverflow.Ellipsis;
            card.Tag = Bold(RLabel(card.Inside, "", 14f, HallInkSoft, false));
            return card;
        }

        // How wide a card is with this many on the fuller side.
        static float ThinWide(int most) => Mathf.Min(ThinMost, 20f + 536f / Mathf.Max(1, most));
        // From one card to the next.
        static float CardStep(int most) => ThinWide(most) - ThinTall * CardsLean + CardsGap;

        // Where the k-th card of a side stands (0 ours), counted from the VS; `mine`: this PC's own is the first of it.
        static Rect CardPlace(int side, int k, int most, bool mine)
        {
            float thin = ThinWide(most), step = CardStep(most);
            if (side == 1) return new Rect(CardsThem + k * step, ThinTop, thin, ThinTall);
            if (!mine) return new Rect(CardsUs - thin - k * step, ThinTop, thin, ThinTall);
            float big = thin + BigMore;
            return k == 0 ? new Rect(CardsUs - big, BigTop, big, BigTall) : new Rect(CardsUs - big - k * step, ThinTop, thin, ThinTall);
        }

        // The card's colours and its place, with its name at `nameTop` and "나" under it.
        static void DressSideCard(SideCard card, Rect place, bool me, float nameTop, float tagTop)
        {
            card.Place = place;
            card.Me = me;
            card.NameTop = nameTop;
            card.Plate.SetFill(me ? HallCream : HallWalnut);
            card.Edge.Set(me ? 3f : 2f, me ? HallGoldText : PickEdge);
            card.Name.style.color = me ? HallInk : HallWhite;
            card.Lay(place, place.height * CardsLean);
            RPlace(card.Name, card.Slant(nameTop + 14f), nameTop, place.width, 28f);
            RPlace(card.Tag, card.Slant(tagTop + 10f), tagTop, place.width, 20f);
            LoadingScreenView.Say(card.Tag, me ? Loc.T("나") : "");
        }

        // The sides' names over their cards: ours and theirs, or a spectator's white and black.
        Label[] BuildTeamHeads(VisualElement parent)
        {
            var heads = new Label[2];
            for (int side = 0; side < 2; side++)
            {
                var head = Headline(RLabel(parent, "", 20f, side == 0 ? HallWhite : HallSoft, false));
                if (side == 0) Left(head); else Right(head);
                head.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 4f, color = new Color(0f, 0f, 0f, .7f) };
                heads[side] = head;
            }
            return heads;
        }

        void SayTeamHeads(Label[] heads)
        {
            bool watching = State.Me < 0;
            Say(heads[0], watching ? Loc.T("백팀") : Loc.T("우리 팀"));
            Say(heads[1], watching ? Loc.T("흑팀") : Loc.T("상대 팀"));
        }

        // Over the outermost card of each side, from the edge its top begins or ends at.
        static void PlaceTeamHeads(Label[] heads, int ours, int theirs, int most, bool mine)
        {
            var left = CardPlace(0, Mathf.Max(0, ours - 1), most, mine);
            var right = CardPlace(1, Mathf.Max(0, theirs - 1), most, false);
            RPlace(heads[0], left.x + left.height * CardsLean + 2f, TeamHeadTop, 300f, 28f);
            RPlace(heads[1], right.xMax - 302f, TeamHeadTop, 300f, 28f);
        }

        // The VS between the sides, in plain white lettering.
        static Label PlainVs(VisualElement parent, float top, float size)
        {
            var vs = Headline(RLabel(parent, "VS", size, HallWhite, false));
            // the title screen's own letters: drawn black and leaning, where the menu's face is only thickened, which
            // breaks its edges at this size
            if (RuntimePanels.TitleFont != null)
            {
                vs.style.unityFont = RuntimePanels.TitleFont;
                vs.style.unityFontStyleAndWeight = FontStyle.Normal;
            }
            RPlace(vs, StageWide / 2f - 252f, top, 500f, size * 1.2f);
            vs.style.textShadow = new TextShadow { offset = new Vector2(0f, size * .04f), blurRadius = size * .11f, color = new Color(0f, 0f, 0f, .78f) };
            return vs;
        }

        // It comes in large and lands at `at`.
        static void SyncVs(Label vs, float t, float at, float from, float gone = 0f)
        {
            float k = Ph(t, at - VsDrop, VsDrop);
            vs.style.opacity = Mathf.Min(1f, k * 4f) * (1f - gone);
            float size = 1f + from * (1f - Eo3(k));
            vs.style.scale = new Scale(new Vector2(size, size));
        }

        const float VsDrop = .16f;

        // A second title in a head's place, for a screen whose title changes while it stands.
        static Label SecondTitle(VisualElement head, string title, float size)
        {
            var name = Headline(Left(RLabel(head, title, size, HallWhite, false)));
            RPlace(name, 0f, 22f, 760f, size * 1.25f);
            name.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = new Color(0f, 0f, 0f, .6f) };
            name.style.opacity = 0f;
            return name;
        }

        // The title a HallHead was built with.
        static Label TitleOf(VisualElement head) => (Label)head.ElementAt(1);

        // ---------------------------------------------------------------- the loading line at the foot

        sealed class LoadLine
        {
            public VisualElement Root, Bar;
            public Label Step, Percent;

            public void Set(string step, int percent)
            {
                LoadingScreenView.Say(Step, string.IsNullOrEmpty(step) ? Loc.T("경기장을 불러오는 중") : step);
                LoadingScreenView.Say(Percent, percent + "%");
                Bar.style.width = LoadWide * Mathf.Clamp01(percent / 100f);
            }
        }

        const float LoadWide = 1200f;

        static LoadLine BuildLoadLine(VisualElement parent)
        {
            var line = new LoadLine { Root = RBox(parent, 0f, 640f, StageWide, 60f) };
            line.Step = Left(RLabel(line.Root, "", 15f, HallSoft, false));
            RPlace(line.Step, 40f, 8f, 700f, 22f);
            line.Percent = Bold(Right(RLabel(line.Root, "", 15f, HallWhite, false)));
            RPlace(line.Percent, 1040f, 8f, 200f, 22f);
            foreach (var word in new[] { line.Step, line.Percent })
                word.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = new Color(0f, 0f, 0f, .7f) };
            var track = RBox(line.Root, 40f, 40f, LoadWide, 4f);
            track.style.backgroundColor = new Color(20 / 255f, 12 / 255f, 8 / 255f, .8f);
            line.Bar = RBox(track, 0f, 0f, 0f, 4f);
            line.Bar.style.backgroundColor = HallGold;
            return line;
        }
    }
}

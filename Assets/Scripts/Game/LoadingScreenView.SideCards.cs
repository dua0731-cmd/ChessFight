using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (2026-12-28, the user's design 8, mock-up 49; R1148's flat cards before it are in git): the players' panels of both modes' first
    // screen, "상대를 찾았습니다" - one leaning panel a player (DuelPanel), our side on a warm stage left of a gold VS, theirs on a blue
    // evening right of it. This PC's own stands next to the VS, larger, and turns to gold when its moment comes. What is in the window is
    // the mode's: Pawn Rush the player's 3D pawn (LoadingScreenView.Versus.cs), Sword Fight the player's Steam picture (.SwordFound.cs).
    public sealed partial class LoadingScreenView
    {
        // The row (stage pixels): the lean of every side of it, a panel's top, the foot of its window and its end; this PC's own the same;
        // the gap between two; how much wider this PC's own is; the VS; the most a row and a panel may take.
        const float PanelLean = .1405f, PanelTop = 157f, PanelFoot = 304f, PanelTall = 401f, MyTop = 124f, MyFoot = 350f, MyTall = 467f,
                    PanelGap = 7f, MyMore = 54f, VsWide = 96f, VsFoot = 336f, RowMost = 1158f, StepMost = 150f, RowMiddle = 621f, RowEnd = PanelTop + PanelTall;

        static readonly Color PanelNumber = new Color32(236, 194, 116, 255), PanelName = new Color32(255, 247, 234, 255), PanelTag = new Color32(206, 184, 150, 255),
                              GoldNumber = new Color32(122, 68, 8, 255), GoldName = new Color32(43, 24, 10, 255), GoldTag = new Color32(104, 62, 18, 255);

        sealed class SideCard
        {
            public VisualElement Root, Words;
            public DuelPanel Panel;
            public HexFace Face;
            public Label Number, Name, Tag;
            public Rect Place;
            public bool Me;
            string fitted;
            int fits;

            // Where the panel's middle is at a height of it.
            public float Middle(float y) => (Place.width + PanelLean * Place.height) * .5f - PanelLean * y;
            // How wide it is from side to side.
            public float Across => Place.width - PanelLean * Place.height;

            public void Lay(Rect at, float lean, float foot)
            {
                RPlace(Root, at.x, at.y, at.width, at.height);
                Panel.Lean = lean;
                Panel.Foot = foot;
            }

            public void Say(string name, float size)
            {
                name = name ?? "";
                if (fitted == name && fits >= FitFrames) return;
                if (fitted != name) { fitted = name; fits = 0; Name.text = name; }
                if (Name.panel == null || !(Name.resolvedStyle.fontSize > 1f)) return;
                // (the first frames still measure the face it had before its style came in)
                fits++;
                Fit(Name, name, size, Across - 10f, 9.5f);
            }

            // Its words in the gold panel's inks, `share` of the way.
            public void Turn(float share)
            {
                Panel.Gold = share;
                Number.style.color = Color.Lerp(PanelNumber, GoldNumber, share);
                Name.style.color = Color.Lerp(PanelName, GoldName, share);
                Tag.style.color = Color.Lerp(PanelTag, GoldTag, share);
            }
        }

        const int FitFrames = 6;

        static Texture2D duelWarm, duelNight;

        static SideCard BuildSideCard(VisualElement parent, bool ours)
        {
            var card = new SideCard { Root = RBox(parent, 0f, 0f, 10f, 10f), Panel = new DuelPanel(ours ? DuelPanel.Kind.Ours : DuelPanel.Kind.Theirs) };
            Fill(card.Panel);
            card.Root.Add(card.Panel);
            card.Words = RLayer(card.Root);
            card.Number = Headline(RLabel(card.Words, "", 27f, PanelNumber, false));
            card.Name = Bold(RLabel(card.Words, "", 13f, PanelName, false));
            card.Name.style.overflow = Overflow.Hidden;
            card.Name.style.textOverflow = TextOverflow.Ellipsis;
            card.Tag = Bold(RLabel(card.Words, "", 10f, PanelTag, false));
            return card;
        }

        // How far it is from one panel to the next with this many on both sides together.
        static float RowStep(int players, bool mine) => Mathf.Min(StepMost, (RowMost - VsWide - (mine ? MyMore : 0f)) / Mathf.Max(2, players));

        // Where a side of the VS stands: where our row begins, across the foot of the panels.
        static float RowLeft(int us, int them, bool mine)
            => RowMiddle - ((us + them) * RowStep(us + them, mine) + VsWide + (mine ? MyMore : 0f)) * .5f;

        // The k-th panel of a side (0 ours) counted from the VS; `mine`: this PC's own is the first of ours.
        static Rect CardPlace(int side, int k, int us, int them, bool mine)
        {
            us = Mathf.Max(1, us);
            them = Mathf.Max(1, them);
            float step = RowStep(us + them, mine), wide = step - PanelGap, left = RowLeft(us, them, mine);
            if (side == 0 && mine && k == 0) return Leaning(left + (us - 1) * step, wide + MyMore, MyTop, MyTall);
            if (side == 0) return Leaning(left + (us - 1 - k) * step, wide, PanelTop, PanelTall);
            return Leaning(VsLeft(us, them, mine) + VsWide + PanelGap + k * step, wide, PanelTop, PanelTall);
        }

        static float VsLeft(int us, int them, bool mine) => RowLeft(us, them, mine) + Mathf.Max(1, us) * RowStep(Mathf.Max(1, us) + Mathf.Max(1, them), mine) + (mine ? MyMore : 0f);

        // The box of a panel whose left side passes `x` at the row's foot.
        static Rect Leaning(float x, float wide, float top, float tall)
            => new Rect(x - PanelLean * (top + tall - RowEnd), top, wide + PanelLean * tall, tall);

        // The panel in its place on its side's stage, with its words standing on its foot.
        static void DressSideCard(SideCard card, Rect place, bool ours, bool me, int number)
        {
            card.Place = place;
            card.Me = me;
            float foot = me ? MyFoot : PanelFoot, grow = Mathf.Clamp(card.Across / (me ? 148f : 94f), .86f, 1.25f), size = (me ? 37f : 27f) * grow;
            card.Lay(place, PanelLean, foot);
            card.Panel.Stage(ours ? duelWarm != null ? duelWarm : duelWarm = Resources.Load<Texture2D>("Backdrops/DuelWarm")
                                  : duelNight != null ? duelNight : duelNight = Resources.Load<Texture2D>("Backdrops/DuelNight"),
                             new Rect(-place.x, -place.y, StageWide, StageTall));
            card.Number.style.fontSize = size;
            Middling(card, card.Number, foot + (me ? 36f : 28f), size * 1.3f);
            Middling(card, card.Name, foot + (me ? 69f : 56f), 24f);
            card.Tag.style.fontSize = me ? 11f : 10f;
            Middling(card, card.Tag, foot + (me ? 92f : 75f), 16f);
            LoadingScreenView.Say(card.Number, number.ToString());
            LoadingScreenView.Say(card.Tag, me ? Loc.T("나") : "");
            card.Turn(0f);
        }

        static void Middling(SideCard card, VisualElement word, float y, float tall) => RPlace(word, card.Middle(y) - card.Across * .5f, y - tall * .5f, card.Across, tall);

        // The sides' names over their panels: ours and theirs, or a spectator's white and black.
        Label[] BuildTeamHeads(VisualElement parent)
        {
            var heads = new Label[2];
            for (int side = 0; side < 2; side++)
            {
                var head = Headline(RLabel(parent, "", 20f, side == 0 ? new Color32(255, 240, 206, 255) : new Color32(206, 204, 236, 255), false));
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

        // Over the outermost panel of each side, from the edge its top begins or ends at.
        static void PlaceTeamHeads(Label[] heads, int us, int them, bool mine)
        {
            var left = CardPlace(0, Mathf.Max(0, us - 1), us, them, mine);
            var right = CardPlace(1, Mathf.Max(0, them - 1), us, them, mine);
            RPlace(heads[0], left.x + left.height * PanelLean + 4f, left.y - 31f, 300f, 26f);
            RPlace(heads[1], right.xMax - 304f, right.y - 31f, 300f, 26f);
        }

        // ---------------------------------------------------------------- the VS between the sides, a panel of gold

        sealed class VsPanel
        {
            public VisualElement Root;
            public DuelPanel Panel;
            public readonly Label[] Letters = new Label[2];
        }

        static VsPanel BuildVsPanel(VisualElement parent)
        {
            var vs = new VsPanel { Root = RBox(parent, 0f, 0f, 10f, 10f), Panel = new DuelPanel(DuelPanel.Kind.Versus) { Lean = PanelLean, Foot = VsFoot } };
            Fill(vs.Panel);
            vs.Root.Add(vs.Panel);
            for (int i = 0; i < 2; i++)
            {
                var letter = Headline(RLabel(vs.Root, i == 0 ? "V" : "S", 88f, new Color32(30, 17, 8, 255), false));
                if (RuntimePanels.TitleFont != null)
                {
                    letter.style.unityFont = RuntimePanels.TitleFont;
                    letter.style.unityFontStyleAndWeight = FontStyle.Normal;
                }
                float y = i == 0 ? 124f : 213f;
                RPlace(letter, PanelLean * (PanelTall - y) + VsWide * .5f - 70f, y - 56f, 140f, 112f);
                vs.Letters[i] = letter;
            }
            var word = Headline(RLabel(vs.Root, Loc.T("대결"), 20f, new Color32(246, 226, 188, 255), false));
            float at = (VsFoot + PanelTall) * .5f;
            RPlace(word, PanelLean * (PanelTall - at) + VsWide * .5f - 60f, at - 16f, 120f, 32f);
            return vs;
        }

        // It falls from above, stretched, lands at `at` with a small bounce and a flash, its letters popping one after the other; `gone`
        // seconds since it was let go: it drops out below.
        void SyncVsPanel(VsPanel vs, float x, float t, float at, float gone)
        {
            float k = Ph(t, at - VsDrop, VsDrop), landed = t - at;
            RPlace(vs.Root, Leaning(x, VsWide, PanelTop, PanelTall).x, PanelTop, VsWide + PanelLean * PanelTall, PanelTall);
            float fall = -760f * (1f - Eo3(k)) + (gone > 0f ? 760f * Io3(Ph(gone, 0f, .22f)) : 0f);
            float bounce = landed >= 0f && landed < .2f ? 12f * Mathf.Sin(Mathf.PI * landed / .2f) * (1f - landed / .2f) : 0f;
            vs.Root.style.translate = new Translate(-PanelLean * (fall + bounce), fall + bounce);
            vs.Root.style.scale = new Scale(new Vector2(1f, k > 0f && k < 1f ? 1f + .16f * Mathf.Sin(Mathf.PI * k) : 1f));
            vs.Root.style.visibility = k > 0f && gone < .22f ? Visibility.Visible : Visibility.Hidden;
            float sweep = Ph(landed, -.04f, .4f);
            vs.Panel.Glint(sweep, sweep < 1f && landed > -.04f ? .75f * (1f - sweep) : 0f);
            vs.Panel.Flash = landed >= 0f ? .7f * GameSettings.FlashScale * (1f - Ph(landed, 0f, .25f)) : 0f;
            for (int i = 0; i < 2; i++)
            {
                float size = landed < 0f ? 1f : 1f + .35f * (1f - Eo3(Ph(landed, i * .06f, .2f)));
                vs.Letters[i].style.scale = new Scale(new Vector2(size, size));
            }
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

        // The title a HallHead was built with.
        static Label TitleOf(VisualElement head) => (Label)head.ElementAt(1);

        // ---------------------------------------------------------------- the loading line at the foot

        sealed class LoadLine
        {
            public VisualElement Root;
            public SquaresBar Bar;
            public Label Step, Percent;

            public void Set(string step, int percent)
            {
                LoadingScreenView.Say(Step, string.IsNullOrEmpty(step) ? Loc.T("경기장을 불러오는 중") : step);
                LoadingScreenView.Say(Percent, percent + "%");
                Bar.Share = percent / 100f;
            }
        }

        static LoadLine BuildLoadLine(VisualElement parent)
        {
            var line = new LoadLine { Root = RBox(parent, 0f, 636f, StageWide, 60f) };
            line.Step = Bold(Left(RLabel(line.Root, "", 13f, new Color32(236, 216, 180, 255), false)));
            RPlace(line.Step, 57f, 5f, 700f, 20f);
            line.Percent = Bold(Right(RLabel(line.Root, "", 14f, HallGoldText, false)));
            RPlace(line.Percent, 1024f, 5f, 200f, 20f);
            foreach (var word in new[] { line.Step, line.Percent })
                word.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 3f, color = new Color(0f, 0f, 0f, .7f) };
            line.Bar = new SquaresBar();
            RPlace(line.Bar, 54f, 30f, 1172f, 13f);
            line.Root.Add(line.Bar);
            return line;
        }
    }
}

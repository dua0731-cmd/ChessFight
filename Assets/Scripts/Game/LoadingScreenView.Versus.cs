using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R625 (11-13): Pawn Rush's versus scene, between finding the players and the mini-game reveal ("현재 매칭씬 구조가
    // 플레이어 찾기 후 이번 판 미니 게임 소개 인데 그 사이에 뭔가 매칭스러운 씬을 추가 하고 싶어"). Of five samples
    // (https://claude.ai/artifact/749X7nB5FUHKMR6MYhhQxn) the user picked D "슬랜트 로스터", asked to match the reveal's look,
    // last about six seconds and be the high-effort one ("와 잘만들었다 수준으로").
    //
    // Second look, the same day: the players' own 3D pawns (VersusStage) in slanted panels that slam down in turn.
    //
    // R1148 (2026-12-23, the user on the mock-ups of the screens after a match is found: "5-B"): the same scene in the look
    // the lobby, the course reveal and the piece pick have. Over the blurred hall, one leaning card a player
    // (LoadingScreenView.SideCards.cs): our side left of the VS, theirs right of it, the first of each nearest it - this
    // PC's own cream and a little taller. Our cards come from above and theirs from below, a pair at a time, each pawn
    // hopping as its card lands; this PC's throws its arms up at MeAt; a plain VS lands between the sides, and every pawn
    // takes its stance. Then each side's cards gather into one of the reveal's two panels and its title takes this one's
    // place. The beats are R632's (a hit every .3 s, so each is heard), and so are the sounds.
    //
    // Like the reveal, every frame is worked out from the time since the host started (LoadingState.Reveal, the shared
    // clock) and the roster as it stood when the scene began, so every PC shows the same frame at the same moment.
    public sealed partial class LoadingScreenView
    {
        // ---- timing (seconds from the host's start: the screen's time) ----

        // The versus scene runs from 0 to VersusMerge, where its panels have gathered into the reveal's; the reveal shows
        // its frame RevealJoin (title and panels in place, nothing rolling yet) from then and plays on from it at
        // VersusSeconds. So the reveal's own times (CountAt, RollLand...) are VersusSeconds - RevealJoin later on screen.
        // R625 (the user on the second look: "중간에 사이에 있는 걸 좀만 더 천천히 해"): every beat of the scene Pace times
        // later than it was (the panels come in 1.2x further apart, the gathering takes 1.2x as long), the hits themselves
        // (drops, bounces, glints, shakes) as crisp as before: the numbers below are the second look's, times Pace.
        const float Pace = 1.2f;
        public const float VersusSeconds = 5.6f * Pace;
        const float VersusMerge = 5.05f * Pace, RevealJoin = .62f;
        const float RevealOffset = VersusSeconds - RevealJoin;

        // The reveal's time at the screen's time `t` (below 0: not showing). Its entrance (title and panels sliding in) is
        // never played: the versus scene ends in the frame it would have ended in.
        static float RevealLocal(float t) => t < 0f ? -1f : Mathf.Max(RevealJoin, t - RevealOffset);

        // The title comes in, then the sides' names; the cards come from StripAt, one side's next player StripStep after the
        // last, each for StripDrop, and bounce for StripBounce.
        // R632 (11-13, 사용자 "매칭 완료 됐을 때 너무 빠르게 후다닥 해버려서 소리가 뭉개져"): the panels came in .09 s apart
        // (white, black, white...), twelve slams in about a second piled on each other (a slam rings ~.17 s). Now both
        // teams' k-th players drop together, mirrored, one slam per pair, .3 s apart: six clear hits, the last landing
        // ~.2 s before this PC's frame (MeAt), the rest of the scene where it was.
        const float VTitleAt = .1f * Pace, VTeamsAt = .2f * Pace, VPlateSlide = .26f;
        const float StripAt = .42f * Pace, StripStep = .25f * Pace, StripDrop = .2f, StripBounce = .18f, StripFrom = 120f;
        // This PC's pawn cheers.
        const float MeAt = 2f * Pace;
        // The VS lands; the screen shakes and the sides jolt TeamJolt px apart.
        const float VsAt = 2.28f * Pace + VsDrop, TeamJolt = 10f;
        // The way out: the VS goes, the cards' insides fade, the sides' names leave, the cards gather and the title swaps
        // (half out, half in).
        const float VsOut = 4.25f * Pace, InsideOut = 4.3f * Pace, TeamsOut = 4.35f * Pace, MergeAt = 4.35f * Pace, TitleSwapAt = 4.45f * Pace, TitleSwap = .34f;

        // ---- layout (the stage's pixels) ----

        // A pawn's height on a card with five a side (this PC's own MineMore larger), taller where the cards are wider, and
        // its turn toward the other side (radians). Its feet stand FeetDown under its card's top.
        const float PawnTall = 178f, PawnMost = 214f, MineMore = 1.14f, PawnTurn = .45f, FeetDown = 262f, MineFeetDown = 300f;
        const float RushNameDown = 28f, RushNameSize = 17f, RushMineSize = 21f;

        sealed class VersusStrip
        {
            public SideCard Card;
            public VisualElement Root;
            // where the card stands and when it comes; from above (-1) or below; its place from the left; the panel it
            // gathers into; its side here, its team, and its place in it
            public float X, W, At, Dir;
            public int Pos, Panel, Side, Team, Order;
            public bool Me;
        }

        VisualElement versus, versusBox, versusCards;
        VisualElement versusTitle;
        Label versusSize, versusVs;
        Label[] versusHeads;
        readonly List<VersusStrip> versusStrips = new List<VersusStrip>();
        readonly List<int> versusUs = new List<int>(), versusThem = new List<int>();
        VersusStage versusStage;
        bool versusFilled;

        // ---- building ----

        void BuildVersus(VisualElement parent)
        {
            versus = RBox(parent, 0f, 0f, StageWide, StageTall);
            versus.style.display = DisplayStyle.None;
            versusBox = RBox(versus, 0f, 0f, StageWide, StageTall);

            // the 3D pawns: built now (while matching), drawn only while the scene plays
            try
            {
                versusStage = new VersusStage();
                int width = Mathf.Clamp(RuntimePanels.CaptureTarget != null ? RuntimePanels.CaptureTarget.width : Screen.width, 960, 1920);
                versusStage.Build(transform, width, Mathf.RoundToInt(width * StageTall / StageWide));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ChessFight] 대결 장면의 3D 폰을 만들지 못했습니다: " + e.Message);
                versusStage?.Dispose();
                versusStage = null;
            }

            // where the reveal's own title stands, so only the words change
            versusTitle = HallHead(versusBox, 64f, 30f, Loc.T("폰 러쉬"), Loc.T("상대를 찾았습니다"), 38f, out versusSize);
            versusHeads = BuildTeamHeads(versusBox);
            versusCards = RBox(versusBox, 0f, 0f, StageWide, StageTall);
            versusVs = PlainVs(versusBox, CardsVsTop, 58f);
            // the reveal's title comes in over this scene as it swaps (SyncVersus)
            revealTitle?.BringToFront();
        }

        void DisposeVersus()
        {
            versusStage?.Dispose();
            versusStage = null;
        }

        // The cards for the roster as it stands now; the scene keeps them whoever leaves or comes meanwhile.
        void FillVersus()
        {
            versusFilled = true;
            versusCards.Clear();
            versusStrips.Clear();
            versusStage?.HideAll();

            Sides(versusUs, versusThem);
            foreach (var side in new[] { versusUs, versusThem })
                if (side.Count > VersusStage.PerTeam) side.RemoveRange(VersusStage.PerTeam, side.Count - VersusStage.PerTeam);
            int most = Mathf.Max(versusUs.Count, versusThem.Count);
            bool mine = State.Me >= 0;
            Say(versusSize, revealSize.text);
            SayTeamHeads(versusHeads);
            PlaceTeamHeads(versusHeads, versusUs.Count, versusThem.Count, most, mine);
            // (from the outermost in, so this PC's own card is over its neighbour)
            for (int k = versusThem.Count - 1; k >= 0; k--) versusStrips.Add(BuildStrip(versusThem[k], 1, k, most, false));
            for (int k = versusUs.Count - 1; k >= 0; k--) versusStrips.Add(BuildStrip(versusUs[k], 0, k, most, mine && k == 0));
            // the sound's cues follow these cards (one slam a pair)
            revealCues = null;
        }

        VersusStrip BuildStrip(int entry, int side, int order, int most, bool me)
        {
            int team = side == 0 ? MyTeam() : 1 - MyTeam(), total = versusUs.Count + versusThem.Count;
            int pos = side == 0 ? versusUs.Count - 1 - order : versusUs.Count + order;
            var place = CardPlace(side, order, most, State.Me >= 0);
            var card = BuildSideCard(versusCards);
            float feet = me ? MineFeetDown : FeetDown, name = feet + RushNameDown;
            DressSideCard(card, place, me, name, name + 32f);
            var s = new VersusStrip
            {
                Card = card, Root = card.Root, X = place.x, W = place.width, Pos = pos, Me = me, Side = side, Team = team, Order = order,
                Panel = total > 0 ? Mathf.Min(PanelCount - 1, side == 0 ? 0 : PanelCount - 1) : 0,
                At = StripAt + order * StripStep, Dir = side == 0 ? -1f : 1f,
            };

            // its pawn: this card's column of the stage's picture, as wide as a card's step so no neighbour is in it
            float step = CardStep(most), tall = Mathf.Min(PawnMost, PawnTall * step / 106f) * (me ? MineMore : 1f);
            float x = place.width / 2f + card.Slant(feet - tall * .5f);
            // (this PC's own is larger, with nobody past its other side: that hand has the room before the VS)
            float left = step * (me ? .56f : .5f), right = me ? step * .5f + 30f : step * .5f;
            var shadow = new SoftOval(new Color(10 / 255f, 5 / 255f, 2 / 255f, me ? .38f : .6f));
            card.Inside.Insert(0, shadow);
            RPlace(shadow, x - tall * .27f, feet - tall * .055f, tall * .54f, tall * .11f);
            if (versusStage?.Texture != null)
            {
                var column = new Rect(x - left, 2f, left + right, feet + 16f);
                var pawn = new RSlant(0f, Color.clear);
                pawn.Picture(versusStage.Texture, 1f);
                pawn.PictureRegion(new Rect((place.x + column.x) / StageWide, 1f - (place.y + column.yMax) / StageTall, column.width / StageWide, column.height / StageTall));
                RPlace(pawn, column.x, column.y, column.width, column.height);
                card.Picture.RemoveFromHierarchy();
                card.Inside.Insert(1, pawn);
                versusStage.Stand(team, order, new Vector2(place.x + x, place.y + feet), side == 1 ? PawnTurn : -PawnTurn, tall / VersusStage.ShownPawnPixels);
            }
            else
            {
                RStretch(card.Picture, Icon(team == 0 ? "Pawn_White" : "Pawn_Black"));
                RPlace(card.Picture, x - tall * .3f, feet - tall * .6f, tall * .6f, tall * .6f);
            }
            return s;
        }

        static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = 0f;
            e.style.width = e.style.height = new Length(100f, LengthUnit.Percent);
        }

        void ResetVersus()
        {
            versusFilled = false;
            if (versus != null) versus.style.display = DisplayStyle.None;
        }

        // ---- each frame ----

        // The versus scene at the screen's time `t`; true while it still covers the reveal (before VersusMerge).
        bool SyncVersus(float t)
        {
            if (versus == null) return false;
            bool on = t >= 0f && t < VersusMerge;
            versus.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return false;
            if (!versusFilled) FillVersus();

            float merge = Eo3(Ph(t, MergeAt, VersusMerge - MergeAt)), inside = 1f - Ph(t, InsideOut, .22f);

            // the title in, and out again as the reveal's takes its place
            float swapHalf = TitleSwap / 2f, titleIn = TitleSwapAt + swapHalf, came = Eo3(Ph(t, VTitleAt, .3f));
            versusTitle.style.opacity = came * (1f - Ph(t, TitleSwapAt, swapHalf));
            versusTitle.style.translate = new Translate(-40f * (1f - came), 0f);
            revealTitle.style.opacity = t < titleIn ? 0f : 1f;
            revealTitle.style.translate = new Translate(-700f * (1f - EoBack(Ph(t, titleIn, swapHalf))), 0f);
            float teams = Ph(t, VTeamsAt, .3f) * (1f - Ph(t, TeamsOut, .2f));
            foreach (var head in versusHeads) head.style.opacity = teams;

            // VS lands: the sides jolt apart and spring back
            float joltAge = t - VsAt, jolt = joltAge >= 0f ? TeamJolt * Mathf.Pow(Mathf.Max(0f, 1f - joltAge / .45f), 2f) * Mathf.Cos(joltAge * 14f) * GameSettings.ShakeScale : 0f;
            SyncVs(versusVs, t, VsAt, 1.2f, Ph(t, VsOut, .2f));

            // the cards: in, a small bounce, and gathered into the reveal's panels
            var shake = Vector2.zero;
            foreach (var s in versusStrips)
            {
                float k = Ph(t, s.At, StripDrop), landed = t - (s.At + StripDrop);
                float fall = s.Dir * StripFrom * (1f - Eo3(k));
                float bounce = landed >= 0f && landed < StripBounce ? -s.Dir * 6f * Mathf.Sin(Mathf.PI * landed / StripBounce) * (1f - landed / StripBounce) : 0f;
                s.Root.style.translate = new Translate((s.Side == 0 ? -1f : 1f) * jolt * (1f - merge), fall + bounce);
                s.Root.style.opacity = Ph(t, s.At, .1f);
                bool own = s.Me;
                s.Card.Say(NameOf(s.Side == 0 ? versusUs : versusThem, s.Order), own ? RushMineSize : RushNameSize);
                s.Card.Inside.style.opacity = inside;
                if (merge > 0f) Gather(s, merge);
                shake += Shake(landed, 2.4f, .16f, s.Pos);
                versusStage?.Pose(s.Team, s.Order, PawnPose(s, t));
            }
            shake += Shake(joltAge, 8f, .36f, 7);
            versusBox.style.translate = new Translate(shake.x, shake.y * .5f);

            if (inside > 0f) versusStage?.Render();
            return true;
        }

        string NameOf(List<int> side, int order) => order < side.Count && side[order] < State.Names.Count ? (State.Names[side[order]] ?? "").Trim() : "";

        // A gathering card takes the place, the shape and the colours of the reveal's panel on its way.
        static void Gather(VersusStrip s, float merge)
        {
            var from = s.Card.Place;
            float x = Mathf.Lerp(from.x, RevealX(s.Panel), merge), top = Mathf.Lerp(from.y, RevealTop, merge);
            float w = Mathf.Lerp(from.width, RevealWide, merge), tall = Mathf.Lerp(from.height, RevealTall, merge);
            s.Card.Lay(new Rect(x, top, w, tall), Mathf.Lerp(CardsLean * from.height, RevealLean, merge));
            s.Card.Plate.SetFill(Color.Lerp(s.Me ? HallCream : HallWalnut, PanelBase, merge));
            var foot = HallRow;
            foot.a = merge;
            s.Card.Plate.Band(tall - RevealBand, foot);
            var edge = s.Me ? HallGoldText : PickEdge;
            edge.a = 1f - merge;
            s.Card.Edge.Set(s.Me ? 3f : 2f, edge);
        }

        // A pawn on the stage at `t`: a hop as its card lands (crouch, up with its arms out, a
        // squash as it lands), breathing and swaying a little; this PC's throws its arms up and hops at MeAt; at VS every
        // pawn leans in with its arms up, ready.
        FigurePose PawnPose(VersusStrip s, float t)
        {
            float turn = s.Side == 1 ? PawnTurn : -PawnTurn;
            var p = new FigurePose { Yaw = turn, Arm = -.8f };
            // idle
            p.Squash = .018f * Mathf.Sin(t * 5.3f + s.Pos * 1.7f);
            p.Yaw += .06f * Mathf.Sin(t * 1.6f + s.Pos * 1.3f);
            // the hit
            float a = t - (s.At + StripDrop);
            if (a >= 0f)
            {
                if (a < .1f) p.Squash += .2f * Mathf.Sin(Mathf.PI * a / .1f);
                float up = Ph(a, .08f, .38f);
                if (up > 0f && up < 1f)
                {
                    float arc = Mathf.Sin(Mathf.PI * up);
                    p.Jump += .38f * arc;
                    p.Squash -= .07f * arc;
                    p.Arm += .5f * arc;
                }
                float land = Ph(a, .46f, .16f);
                if (land > 0f && land < 1f) p.Squash += .12f * Mathf.Sin(Mathf.PI * land);
            }
            // this PC's cheer
            if (s.Me)
            {
                float c = t - MeAt;
                if (c >= 0f && c < 1.1f)
                {
                    float arms = Eo3(Ph(c, 0f, .18f)) * (1f - Ph(c, .8f, .3f));
                    p.Arm = Mathf.Lerp(p.Arm, 1.8f, arms);
                    float hop = Ph(c, .05f, .4f);
                    if (hop > 0f && hop < 1f) p.Jump += .3f * Mathf.Sin(Mathf.PI * hop);
                }
            }
            // the stance at VS
            float stance = Eo3(Ph(t, VsAt, .22f));
            if (stance > 0f)
            {
                // arms only a little up: straight out they would reach past the card's column
                p.Lean += .22f * stance;
                p.Arm = Mathf.Lerp(p.Arm, -.5f, stance);
                float hit = t - VsAt;
                if (hit < .25f) p.Squash += .14f * (1f - hit / .25f);
            }
            return p;
        }

        static float Io3(float x) => x < .5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
    }
}

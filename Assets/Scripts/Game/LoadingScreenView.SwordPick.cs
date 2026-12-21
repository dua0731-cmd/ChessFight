using System;
using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // Sword Fight's entrance screen from the host's start (R624, 11-13). The piece pick moved here from the match scene
    // (사용자: "플레이어 찾기 후 매칭 스러운 걸 뭔가 추가 후 지금 소드파이트 기물 선택을 매칭으로 가지고 오고 싶어"), in the
    // order the user set on the canvas https://claude.ai/artifact/P4pMoyFbZdQrjixsfSfbNe ("전체 흐름을 1>2>3>A로 하자"):
    //   ① "매칭 완료!" - the two teams' player cards drop in facing each other (a ranked lineup, R637), a big VS slams down
    //      (SwordPickDraft.FoundSeconds);
    //   ② "기물을 선택하십시오" - five piece cards (1~5 or a click marks one, Space / Enter / a double click confirms it,
    //      SwordPickRequested), a teammate's piece greyed out with their name, the seconds left (PickSeconds);
    //   ③ "우리 팀이 선택한 기물" - our side's pieces (R972: no "자동 배정" tag on those drawn at the close) (TeamSeconds);
    //   ④ A "갈라지는 결투" - the screen splits on a diagonal, our side's pieces from the left and theirs from the right
    //      (their picks shown for the first time), a sword that cuts the seam gold (R636) and a flash where they meet, a VS slam and a shake
    //      (ClashSeconds), then it holds while the scene finishes loading, and the match's own 3·2·1 follows.
    // Every frame comes from LoadingState.Reveal (seconds since the host started, on the shared clock) and the picks the
    // session reads (MatchLoader fills State.Picks), so every PC is at the same beat; only the close of the picks is this
    // PC's own moment when every player picked early. The match scene waits to switch on until ④ has played
    // (SwordHolding), as Pawn Rush's course reveal does, since switching on freezes the frame.
    // Laid out on the canvas's 1280 x 720 stage and scaled to fit, in the course reveal's colours (C1: ebony, ivory,
    // brass) with our side blue and theirs red (R534). The pieces are flat chess icons as boards and chess apps draw them
    // (사용자 "사진으로 그냥 가져다 붙여 놓은 거 같은 느낌 … 실제 체스에서 쓰는 아이콘으로": the rendered figures went),
    // Resources/Loading/ChessIcons, drawn by ArtSource/Loading/ChessIcons/chess_icons.py: a white piece ivory with an
    // ebony line, a black piece ebony with a gold line (the black team's set, R527).
    public sealed partial class LoadingScreenView
    {
        // ---- timing (seconds) ----

        // After the picks close: our team's pieces, then the clash; the scene may switch on once both have played.
        // R645 (11-14, 사용자 "칼을 베서 자르는 게 너무 빨라서 안보이고"): the clash runs .4 s longer for the slower cut.
        const float TeamSeconds = 3f, ClashSeconds = 3.9f;
        // ① the plates come in one after another from FoundPlateAt, the VS slams at FoundVsAt
        const float FoundPlateAt = .15f, FoundPlateStep = .08f, FoundVsAt = .55f;
        // ④ the halves meet at ClashHit (the cut, the flash, the shake), the VS slams at ClashVsAt, the plate drops at ClashTitleAt
        // R645: the halves now meet first (ClashMeet), then the sword comes into sight and its tip crosses the middle at
        // ClashHit; the VS waits until the cut is open, so nothing covers the blade.
        const float ClashMeet = .45f, ClashHit = .85f, ClashVsAt = 1.15f, ClashTitleAt = 1.6f;

        // ---- colours ----

        static readonly Color SideUs = MenuArt.Hex(0x1e78be), SideThem = MenuArt.Hex(0xc8283c), UsDeep = MenuArt.Hex(0x0c1824),
                              ThemDeep = MenuArt.Hex(0x240c0c), UsLight = MenuArt.Hex(0x6fb3e8), ThemLight = MenuArt.Hex(0xef7f8c),
                              Gold = MenuArt.Hex(0xf5d180), CardFace = new Color(.285f, .164f, .095f, .91f), CardMarked = MenuArt.Hex(0x986027),
                              CardMine = MenuArt.Hex(0x825125),
                              Flash = MenuArt.Hex(0xfff6e2), AutoTag = MenuArt.Hex(0x5a4630);
        static readonly Color InkSoft = new Color(239 / 255f, 230 / 255f, 210 / 255f, .72f);

        // R637 (11-13, 사용자 "여기 좀 더 경쟁 매칭 스럽게 바꿔줘"): ① as a ranked lineup - one tall card per player, the two
        // teams facing each other across the VS, this PC's player nearest the VS; on each card the team's pawn, dimmed,
        // waiting for the piece picked next, the name and what the player is (나 / 봇 / 플레이어, 방장). Each card drops in
        // and lands with a faint flash and a light sweeping over it. R638 (사용자 "살짝 좀 오바한 느낌이야 … 전체적인 컬러랑
        // 잘 안어울려"): in the pick's colours - ebony cards with a brass foot and brass tags, this PC's card lit ivory
        // round its edge as on the pick and team screens; the blue and red only in the team names (no washes, no team
        // banners or frames), the match a plain line, the cards and the VS a little smaller.
        sealed class FoundCard
        {
            public VisualElement Root, Emblem;
            public SoftEdge Edge;
            public RSlant Face, Flash;
            public Label Name, Tag;
            public string Icon = "";
            public float Wide;
        }

        sealed class PickCard
        {
            public PieceKind Piece;
            public VisualElement Root, Figure;
            public SoftEdge Edge;
            public RSlant Face;
            public Label Tag;
            public string FigureKey = "";
        }

        sealed class TeamCard
        {
            public VisualElement Root, Figure;
            public SoftEdge Edge;
            public RSlant Face;
            public Label Owner, Tag, Name, Skill;
            public string FigureKey = "";
        }

        // R624 11-13 (사용자 "테두리 색 지워주고 자연스럽게"): a card has no rim line; widening, fading layers behind it give
        // a soft edge instead - a shadow while it is free, a brass glow when marked, an ivory glow once it is mine.
        // R624 11-13 (사용자 "테두리랑 vs 문구에 층 처럼 보여 자연스럽게 이어지게"): 3 layers (3 / 7 / 12 px) showed as steps;
        // now Layers thin ones, packed closer near the card, each adding the same little, so the glow fades smoothly.
        // R974 (사용자, 고르기 카드 사진: "기물 고를 때 나오는 하얀색 테두리랑 여기 금색 테두리 그래픽이 아쉬워서 좋게
        // 바꿔줘"): the 14 stacked parallelograms still read as rough bands. Now one element draws, behind the card:
        //  - a halo that falls off smoothly (one mesh ring from the card's edge out to Reach, its alpha easing to clear
        //    over a few stops - no stacked layers),
        //  - and, when marked (brass) or mine (ivory) only, a crisp 1.6 px rim right outside the card's edge (R975: the
        //    art-deco L corners R974 also put there were taken out again).
        // A free card (black) keeps only the halo, as a soft shadow.
        sealed class SoftEdge
        {
            readonly CardFrame frame;

            public SoftEdge(VisualElement root, float lean)
            {
                frame = new CardFrame(lean);
                root.Add(frame);
            }

            public void Place(float w, float h) => RPlace(frame, 0f, 0f, w, h);

            public void Set(Color color) => frame.Set(color);
        }

        sealed class CardFrame : VisualElement
        {
            const float Reach = 18f, ShadowReach = 16f, Rim = 1.6f;
            // the halo's alpha at these distances out (fractions of its reach), times its strength
            static readonly float[] HaloAt = { 0f, .15f, .4f, .7f, 1f }, HaloAlpha = { 1f, .62f, .26f, .07f, 0f };

            readonly float lean;
            Color color = Color.clear;

            static readonly List<Vector2> Shape = new List<Vector2>(4), Inner = new List<Vector2>(4), Outer = new List<Vector2>(4);

            public CardFrame(float lean)
            {
                this.lean = lean;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(Color value)
            {
                if (value == color) return;
                color = value;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f || color.a <= 0f) return;
                float pixel = RSlant.PixelOf(this, w);
                Shape.Clear();
                Shape.Add(new Vector2(lean, 0f));
                Shape.Add(new Vector2(w, 0f));
                Shape.Add(new Vector2(w - lean, h));
                Shape.Add(new Vector2(0f, h));

                // a free card's shadow, or a marked / mine card's glow
                bool lit = color.r + color.g + color.b > .3f;
                float reach = lit ? Reach : ShadowReach, strength = lit ? .42f : .6f;
                for (int k = 0; k + 1 < HaloAt.Length; k++)
                {
                    Color a = color, b = color;
                    a.a = strength * HaloAlpha[k];
                    b.a = strength * HaloAlpha[k + 1];
                    Ring(context, reach * HaloAt[k], reach * HaloAt[k + 1], a, b);
                }
                if (!lit) return;

                // the rim, with a pixel's fade on its outer side
                Color rim = color, clear = color;
                rim.a = .95f;
                clear.a = 0f;
                Ring(context, 0f, Rim, rim, rim);
                Ring(context, Rim, Rim + pixel, rim, clear);
                // R975 (사용자 "매칭이랑 기물고를 때 ㄴ 자는 지워주고"): R974's art-deco L corners are gone
            }

            // The band between the card's outline pushed out by `from` and by `to` (mitred at the corners), its colour
            // running from `a` on the inside to `b` on the outside.
            void Ring(MeshGenerationContext context, float from, float to, Color a, Color b)
            {
                Push(Inner, from);
                Push(Outer, to);
                int n = Shape.Count;
                var mesh = context.Allocate(2 * n, n * 6);
                Color32 ca = a, cb = b;
                for (int k = 0; k < n; k++) mesh.SetNextVertex(new Vertex { position = new Vector3(Inner[k].x, Inner[k].y, Vertex.nearZ), tint = ca });
                for (int k = 0; k < n; k++) mesh.SetNextVertex(new Vertex { position = new Vector3(Outer[k].x, Outer[k].y, Vertex.nearZ), tint = cb });
                for (int k = 0; k < n; k++)
                {
                    ushort i0 = (ushort)k, i1 = (ushort)((k + 1) % n), o0 = (ushort)(n + k), o1 = (ushort)(n + (k + 1) % n);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i1);
                }
            }

            // the outline with every edge moved out by `by` (clockwise with y down: an edge's outward side is its left)
            static void Push(List<Vector2> into, float by)
            {
                into.Clear();
                int n = Shape.Count;
                for (int k = 0; k < n; k++)
                {
                    Vector2 prev = (Shape[k] - Shape[(k + n - 1) % n]).normalized, next = (Shape[(k + 1) % n] - Shape[k]).normalized;
                    Vector2 a = new Vector2(prev.y, -prev.x), b = new Vector2(next.y, -next.x);
                    float along = 1f + Vector2.Dot(a, b);
                    var mitre = along > .25f ? (a + b) / along : (a + b).normalized * 2f;
                    into.Add(Shape[k] + mitre * by);
                }
            }
        }

        sealed class Chip
        {
            public RSlant Face;
            public Label Text;
        }

        VisualElement sword, swordBox, swordStage, swordDim;
        readonly List<VisualElement> swordHides = new List<VisualElement>();
        Texture2D swordVignette;
        bool swordShown;
        // The moment (Reveal seconds) this PC saw the picks close, -1 before.
        float swordClosedAt = -1f;
        // The card marked (a click, 1~5) and the one sent, waiting for the session to show it as ours.
        PieceKind? swordMarked, swordAsked;
        int swordScreen = -1;

        // ① found
        VisualElement foundGroup;
        VisualElement foundTitle, foundInfo;
        Label foundVs, foundSize;
        readonly VisualElement[] foundHeads = new VisualElement[2];
        readonly Label[] foundCounts = new Label[2];
        readonly List<RSlant> foundSquares = new List<RSlant>();
        readonly List<FoundCard>[] foundCards = { new List<FoundCard>(), new List<FoundCard>() };
        int foundLaid = -1;
        // the lineup (R637): the cards stand from LineupTop, LineupTall high, each side's within LineupWide of the
        // LineupMiddle-wide gap in the middle where the VS stands, at most CardWideMax across and LineupGap apart
        const float LineupTop = 222f, LineupTall = 300f, LineupWide = 500f, LineupMiddle = 170f, LineupGap = 14f,
                     CardWideMax = 140f, CardLean = 2f, FoundVsScale = .66f;
        static readonly Color NameZone = MenuArt.Hex(0x3e2519);
        // ② pick
        VisualElement pickGroup, pickConfirm, pickTitle;
        RSlant pickTimer;
        Label pickClock, pickHint;
        readonly List<PickCard> pickCards = new List<PickCard>();
        readonly List<Chip> pickChips = new List<Chip>();
        // ③ team
        VisualElement teamGroup;
        RSlant teamTitle, teamBar;
        Label teamLoad, teamPercent;
        readonly List<TeamCard> teamCards = new List<TeamCard>();
        // ④ clash
        VisualElement clashGroup, clashShake, clashFlash;
        SwordPoly clashLeft, clashRight;
        SwordCut clashCut;
        SwordEmbers clashEmbers;
        VisualElement clashTitle, clashSword;
        Label clashVs, clashSub;
        readonly List<VisualElement>[] clashFigures = { new List<VisualElement>(), new List<VisualElement>() };
        // R976: each piece's reflection and contact shadow, the arena's stills (floor, far wall) for each side, and the
        // sides' piece counts the halves were last dressed for
        readonly List<FigureMirror>[] clashMirrors = { new List<FigureMirror>(), new List<FigureMirror>() };
        readonly List<SoftOval>[] clashShadows = { new List<SoftOval>(), new List<SoftOval>() };
        readonly Texture2D[] arenaFloor = new Texture2D[2], arenaWall = new Texture2D[2];
        int clashDressed = -1;
        // R977: the clash's pieces as 3D models (SwordClashFigures)
        readonly SwordClashFigures clashModels = new SwordClashFigures();
        readonly List<VisualElement> clashGhosts = new List<VisualElement>(), clashSparks = new List<VisualElement>();

        // R636 (11-13, 사용자 "여기 노란색 대각선으로 슬라이스 된 부분 실제 칼로 자르는 연출을 넣어줘"): a longsword
        // (Resources/Loading/SwordPick/ClashSword, drawn by ArtSource/Loading/SwordPick/Blade/clash_sword.py) flies down the
        // seam tip first, so fast it leaves a few fading after-images; the gold cut opens behind its tip, white-hot where the
        // tip is, and cools; steel sparks fly from the tip forward and to both sides; once the tip is out at the bottom the
        // two halves slip along the cut (ours down, theirs up) and part a little, the gold showing between them. The tip
        // crosses the middle of the screen at ClashHit, where the flash, the shake and the clash sound already were.
        const string ClashSwordPath = "Loading/SwordPick/ClashSword";
        // R975: the arena's board for the clash's floors (ArenaFloorUs / ArenaFloorThem)
        const string ArenaFloorPath = "Loading/SwordPick/ArenaFloor";
        // R976: the arena's far wall above it (ArenaWallUs: the window and its night sky, from the white side; ArenaWallThem:
        // the dark book cases, from a corner), both cut from the same SwordArenaShot stills
        const string ArenaWallPath = "Loading/SwordPick/ArenaWall";
        static readonly Vector2 CutTop = new Vector2(781f, 0f), CutBottom = new Vector2(499f, 720f);
        // the sword on the stage (its picture is 2048 x 256), how far above the top its tip starts, how fast it goes, and how
        // far it leans off the seam about its tip (degrees), so the cut glowing behind the tip shows beside the blade
        const float BladeLong = 720f, BladeTall = 90f, SwingFrom = -140f, SwingSpeed = 2600f, BladeTilt = 6f;
        // R645: 7800 px/s crossed the screen in a tenth of a second and could not be seen; 2600 takes about .3 s.
        // the cut's width (across, as before), its white-hot stretch behind the tip, how far the halves slip and part
        const float CutWide = 8f, CutHot = 130f, CutSlip = 9f, CutPart = 3f;
        static readonly float[] GhostBack = { 50f, 105f, 165f }, GhostAlpha = { .34f, .18f, .08f };
        const int SparkCount = 12;

        readonly List<int> sideUs = new List<int>(), sideThem = new List<int>();
        // R624 11-13 (사용자 "vs 문구에 코팅처럼"): the lacquer coat on ①'s and ④'s VS (TextCoat)
        TextCoat foundCoat, clashCoat;
        static readonly Color VsGloss = new Color(1f, 1f, 1f, .55f), VsGlint = new Color(1f, 1f, 1f, .95f);
        const float VsFrom = 430f, VsTo = 870f;

        /// <summary>While Sword Fight's screens play (the picks open, then ③ and ④), the match scene waits to switch on:
        /// MatchLoader asks this.</summary>
        public bool SwordHolding => sword != null && State.SwordPick && !State.Matching && State.Reveal >= 0f
                                    && (swordClosedAt < 0f || State.Reveal - swordClosedAt < TeamSeconds + ClashSeconds);

        // ---------------------------------------------------------------- building

        void BuildSword(VisualElement stage)
        {
            if (screen == null) return;
            swordStage = stage;
            // what the screens cover: the team lists, the title, the VS, the buttons, the progress line and the tip
            foreach (var name in new[] { "load-side-white", "load-side-black", "load-shade", "load-roster-white", "load-roster-black", "load-start-note", "load-tip" })
            {
                var e = screen.Q<VisualElement>(name);
                if (e != null) swordHides.Add(e);
            }
            foreach (var cls in new[] { "load-head", "load-vs-row", "load-allin-row", "load-cancel-row", "load-progress" })
            {
                var e = screen.Q<VisualElement>(className: cls);
                if (e != null) swordHides.Add(e);
            }

            sword = RLayer(screen);
            sword.name = "sword-pick";
            sword.style.display = DisplayStyle.None;
            swordDim = RLayer(sword);
            DressArrival(swordDim, "court2", .55f);
            swordVignette = MenuMarks.Vignette(MenuArt.Hex(0x381c0d), .09f, .65f);
            RStretch(RLayer(swordDim), swordVignette);

            swordBox = RBox(sword, 0f, 0f, StageWide, StageTall);
            swordBox.style.transformOrigin = new TransformOrigin(0f, 0f);
            BuildFound(swordBox);
            BuildPick(swordBox);
            BuildTeam(swordBox);
            BuildClash(swordBox);
            WarmSwordClips();
        }

        RSlant TitlePlate(VisualElement parent, string text, float width)
        {
            var plate = new RSlant(14f, Ivory);
            RPlace(plate, 56f, 26f, width, 66f);
            var label = RLabel(plate, text, 40f, Ebony, true);
            RPlace(label, 0f, 0f, width, 66f);
            parent.Add(plate);
            return plate;
        }

        static Label Left(Label label)
        {
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            return label;
        }

        static Label Right(Label label)
        {
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }

        static Label Bold(Label label)
        {
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        static Label BigVs(VisualElement parent, float top)
        {
            var vs = RLabel(parent, "VS", 190f, Ivory, false);
            RPlace(vs, 0f, top, StageWide, 200f);
            vs.style.textShadow = new TextShadow { offset = new Vector2(9f, 9f), blurRadius = 0f, color = Brass };
            var font = RuntimePanels.TitleFont;
            if (font != null) vs.style.unityFont = font;
            else RuntimePanels.Display(vs);
            return vs;
        }

        void BuildFound(VisualElement box)
        {
            foundGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            // R645: game lines, not sentences ("상대를 찾았습니다 / 곧 대결이 시작됩니다" read like an editor's notice)
            foundTitle = BuildMatchAnnouncement(foundGroup, Loc.T("소드 파이트"), 22f, 46f, false, Loc.T("매칭 완료"), "");
            // the match under the title, one quiet line: the sides' size and the rule
            foundInfo = RBox(foundGroup, 0f, 134f, StageWide, 24f);
            foundSize = RLabel(foundInfo, "", 15f, InkSoft, false);
            RPlace(foundSize, 0f, 0f, StageWide, 24f);
            for (int side = 0; side < 2; side++)
            {
                // R638 the team's name over its lineup in its light colour (as before R637), the head count beside it;
                // the team colours stay in these words only, the cards are ebony and brass like the pick's
                float near = side == 0 ? StageWide / 2f - LineupMiddle / 2f : StageWide / 2f + LineupMiddle / 2f;
                var head = RBox(foundGroup, side == 0 ? near - LineupWide : near, LineupTop - 34f, LineupWide, 22f);
                foundHeads[side] = head;
                var name = Bold(side == 0 ? Left(RLabel(head, Loc.T("우리 팀"), 14f, UsLight, false)) : Right(RLabel(head, Loc.T("상대 팀"), 14f, ThemLight, false)));
                RPlace(name, 4f, 0f, LineupWide - 8f, 22f);
                name.style.letterSpacing = 6f;
                var count = side == 0 ? Right(RLabel(head, "", 13f, InkSoft, false)) : Left(RLabel(head, "", 13f, InkSoft, false));
                RPlace(count, 4f, 0f, LineupWide - 8f, 22f);
                foundCounts[side] = count;
                for (int i = 0; i < LoadingStudio.PerTeam; i++)
                {
                    var card = new FoundCard { Root = RBox(foundGroup, 0f, 0f, 10f, 10f) };
                    card.Edge = new SoftEdge(card.Root, CardLean);
                    card.Face = new RSlant(CardLean, CardFace);
                    card.Root.Add(card.Face);
                    card.Emblem = RBox(card.Root, 0f, 0f, 10f, 10f);
                    card.Emblem.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    card.Emblem.style.opacity = .45f;
                    card.Name = Bold(RLabel(card.Root, "", 22f, Ivory, true));
                    card.Name.style.overflow = Overflow.Hidden;
                    card.Name.style.textOverflow = TextOverflow.Ellipsis;
                    card.Name.style.whiteSpace = WhiteSpace.NoWrap;
                    card.Tag = Bold(RLabel(card.Root, "", 13f, Brass, false));
                    card.Flash = new RSlant(CardLean, Flash);
                    card.Flash.style.opacity = 0f;
                    card.Root.Add(card.Flash);
                    foundCards[side].Add(card);
                }
            }
            foundVs = BigVs(foundGroup, LineupTop + LineupTall / 2f - 100f);
            foundCoat = TextCoat.Apply(foundVs, StageWide, 200f, VsGloss, VsGlint, VsFrom, VsTo);
            var soon = RLabel(foundGroup, Loc.T("곧 기물을 선택합니다"), 18f, InkSoft, false);
            RPlace(soon, 0f, 572f, StageWide, 26f);
            const float w = 120f, gap = 12f;
            float left = (StageWide - (3f * w + 2f * gap)) / 2f;
            for (int k = 0; k < 3; k++)
            {
                var square = new RSlant(8f, DotOff);
                RPlace(square, left + k * (w + gap), 606f, w, 12f);
                square.Bar(0f, 12f, Brass);
                foundGroup.Add(square);
                foundSquares.Add(square);
            }
        }

        void BuildPick(VisualElement box)
        {
            pickGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            pickTitle = BuildMatchAnnouncement(pickGroup, Loc.T("소드 파이트"), 16f, 40f, true, Loc.T("기물 선택"), "");
            pickClock = Right(RLabel(pickGroup, "15", 56f, Ivory, false));
            RPlace(pickClock, 960f, 28f, 210f, 62f);
            pickClock.style.textShadow = new TextShadow { offset = new Vector2(4f, 4f), blurRadius = 0f, color = Brass };
            var font = RuntimePanels.TitleFont;
            if (font != null) pickClock.style.unityFont = font;
            var unit = Left(RLabel(pickGroup, Loc.T("초"), 16f, InkSoft, false));
            RPlace(unit, 1178f, 52f, 40f, 30f);
            pickTimer = new RSlant(6f, DotOff);
            RPlace(pickTimer, 996f, 98f, 220f, 10f);
            pickTimer.Bar(0f, 10f, Brass);
            pickGroup.Add(pickTimer);

            // R624 11-13 (사용자 "테두리 색 지워주고 자연스럽게 … 기물 선택하는 칸을 좀 더 넓게 … 좀더 크게"): wider and taller
            // cards (210 x 380 -> 236 x 424) across the stage, a bigger piece (160 -> 200), no rim line (SoftEdge instead).
            // R624 11-13 (사용자 "기물 선택 칸 옆으로 좀 더 넓게"): 236 -> 250 wide, 6 apart, the five across nearly all the
            // stage; the chips and the confirm button keep RowMargin from its sides.
            const float cardW = 216f, cardH = 367f, cardStep = 230f, cardTop = 151f, cardLean = 2f, RowMargin = 48f;
            float cardsLeft = (StageWide - (cardStep * 4f + cardW)) / 2f;
            var pieces = SwordMatchRules.Pickable;
            for (int i = 0; i < pieces.Length; i++)
            {
                var piece = pieces[i];
                var card = new PickCard { Piece = piece, Root = RBox(pickGroup, cardsLeft + cardStep * i, cardTop, cardW, cardH) };
                card.Root.pickingMode = PickingMode.Position;
                card.Edge = new SoftEdge(card.Root, cardLean);
                card.Edge.Place(cardW, cardH);
                card.Face = new RSlant(cardLean, CardFace);
                RPlace(card.Face, 0f, 0f, cardW, cardH);
                card.Face.Bar(cardH - 8f, 8f, Brass);
                card.Root.Add(card.Face);
                var number = Left(RLabel(card.Root, (i + 1).ToString(), 32f, Brass, false));
                RPlace(number, 14f, 10f, 39f, 36f);
                if (font != null) number.style.unityFont = font;
                card.Tag = Bold(Right(RLabel(card.Root, "", 14f, Brass, false)));
                RPlace(card.Tag, cardW - 156f, 18f, 136f, 20f);
                card.Figure = RBox(card.Root, (cardW - 178f) / 2f, 33f, 178f, 178f);
                var name = RLabel(card.Root, Loc.T(ChessPieces.Name(piece)), 30f, Ivory, true);
                RPlace(name, 0f, 214f, cardW, 42f);
                var skill = Left(RLabel(card.Root, "F  " + Loc.T(SwordSkillNames.Skill(piece)), 15f, Ivory, false));
                RPlace(skill, 17f, 274f, cardW - 30f, 24f);
                var edge = Left(RLabel(card.Root, "E  " + Loc.T(SwordSkillNames.Edge(piece)), 15f, Ivory, false));
                RPlace(edge, 17f, 308f, cardW - 30f, 24f);
                card.Root.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 0) return;
                    MarkPiece(piece);
                    if (e.clickCount >= 2) ConfirmPiece(piece);
                });
                pickCards.Add(card);
            }

            for (int i = 0; i < LoadingStudio.PerTeam; i++)
            {
                var chip = new Chip { Face = new RSlant(1f, CardFace) };
                RPlace(chip.Face, RowMargin + 150f * i, 551f, 142f, 40f);
                chip.Text = Bold(RLabel(chip.Face, "", 15f, Ivory, false));
                RPlace(chip.Text, 0f, 0f, 142f, 40f);
                pickGroup.Add(chip.Face);
                pickChips.Add(chip);
            }

            pickConfirm = RBox(pickGroup, StageWide - RowMargin - 210f, 616f, 210f, 52f);
            pickConfirm.pickingMode = PickingMode.Position;
            var shadow = RBox(pickConfirm, 2f, 4f, 206f, 50f);
            shadow.style.backgroundColor = new Color(0f, 0f, 0f, .35f);
            shadow.style.borderTopLeftRadius = shadow.style.borderTopRightRadius =
                shadow.style.borderBottomLeftRadius = shadow.style.borderBottomRightRadius = 8f;
            var button = RBox(pickConfirm, 0f, 0f, 210f, 52f);
            button.name = "pick-confirm-face";
            button.AddToClassList("face-queue");
            var press = Left(RLabel(button, Loc.T("확정"), 22f, Ebony, true));
            RPlace(press, 22f, 0f, 84f, 52f);
            var key = RBox(button, 126f, 12f, 64f, 28f);
            key.style.backgroundColor = new Color(.21f, .08f, .02f, .13f);
            key.style.borderTopLeftRadius = key.style.borderTopRightRadius =
                key.style.borderBottomLeftRadius = key.style.borderBottomRightRadius = 5f;
            var shortcut = RLabel(key, "SPACE", 12f, Ebony, false);
            shortcut.style.letterSpacing = 1.2f;
            RPlace(shortcut, 0f, 0f, 64f, 28f);
            pickConfirm.RegisterCallback<PointerEnterEvent>(e =>
            {
                button.style.backgroundImage = new StyleBackground(LobbyArt.Court("queue_hover"));
                button.style.translate = new Translate(0f, -1f);
            });
            pickConfirm.RegisterCallback<PointerLeaveEvent>(e =>
            {
                button.style.backgroundImage = StyleKeyword.Null;
                button.style.translate = new Translate(0f, 0f);
            });
            pickConfirm.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0 && swordMarked.HasValue) ConfirmPiece(swordMarked.Value);
            });

            pickHint = RLabel(pickGroup, "", 16f, InkSoft, false);
            RPlace(Left(pickHint), RowMargin, 626f, StageWide - 340f, 33f);
        }

        void BuildTeam(VisualElement box)
        {
            teamGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            teamTitle = TitlePlate(teamGroup, Loc.T("우리 팀이 선택한 기물"), 450f);
            for (int i = 0; i < LoadingStudio.PerTeam; i++)
            {
                var card = new TeamCard { Root = RBox(teamGroup, 0f, 0f, 220f, 360f) };
                card.Edge = new SoftEdge(card.Root, 2f);
                card.Face = new RSlant(2f, CardFace);
                card.Root.Add(card.Face);
                card.Owner = Bold(Left(RLabel(card.Root, "", 14f, Brass, false)));
                card.Tag = Bold(RLabel(card.Root, Loc.T("자동 배정"), 13f, Ivory, false));
                card.Tag.style.backgroundColor = AutoTag;
                card.Figure = RBox(card.Root, 0f, 0f, 10f, 10f);
                card.Name = RLabel(card.Root, "", 32f, Ivory, true);
                card.Skill = RLabel(card.Root, "", 15f, InkSoft, false);
                teamCards.Add(card);
            }
            teamLoad = Left(RLabel(teamGroup, "", 16f, InkSoft, false));
            RPlace(teamLoad, 260f, 610f, 600f, 24f);
            teamPercent = Bold(Right(RLabel(teamGroup, "", 16f, Ivory, false)));
            RPlace(teamPercent, 860f, 610f, 160f, 24f);
            teamBar = new RSlant(4f, DotOff);
            RPlace(teamBar, 260f, 642f, 760f, 9f);
            teamBar.Bar(0f, 9f, Gold);
            teamGroup.Add(teamBar);
            var then = RLabel(teamGroup, Loc.T("모두 준비되면 화면이 열리고 경기장에서 3 · 2 · 1"), 14f, new Color(Ivory.r, Ivory.g, Ivory.b, .6f), false);
            RPlace(then, 0f, 664f, StageWide, 22f);
        }

        void BuildClash(VisualElement box)
        {
            clashGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            clashGroup.style.overflow = Overflow.Hidden;
            clashShake = RBox(clashGroup, 0f, 0f, StageWide, StageTall);
            // the halves reach 40 px past the stage on every side, so their slip along the cut never shows an edge
            clashLeft = new SwordPoly(UsDeep, new Vector2(-40f, -40f), new Vector2(SeamX(-40f), -40f), new Vector2(SeamX(760f), 760f), new Vector2(-40f, 760f));
            RPlace(clashLeft, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashLeft);
            clashRight = new SwordPoly(ThemDeep, new Vector2(SeamX(-40f), -40f), new Vector2(StageWide + 40f, -40f), new Vector2(StageWide + 40f, 760f), new Vector2(SeamX(760f), 760f));
            RPlace(clashRight, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashRight);
            // R973 (시안 D) a floor and team-coloured fog under each side's pieces; R975 the floor a still of the real arena;
            // R976 placed for where the feet are (DressClash, from SyncClash once the sides are known), with a far wall
            arenaFloor[0] = Resources.Load<Texture2D>(ArenaFloorPath + "Us");
            arenaFloor[1] = Resources.Load<Texture2D>(ArenaFloorPath + "Them");
            arenaWall[0] = Resources.Load<Texture2D>(ArenaWallPath + "Us");
            arenaWall[1] = Resources.Load<Texture2D>(ArenaWallPath + "Them");
            clashDressed = -1;
            var ours = Bold(Left(RLabel(clashLeft, Loc.T("우리 팀"), 16f, UsLight, false)));
            RPlace(ours, 60f, 150f, 300f, 24f);
            ours.style.letterSpacing = 6f;
            var theirs = Bold(Right(RLabel(clashRight, Loc.T("상대 팀"), 16f, ThemLight, false)));
            RPlace(theirs, 920f, 546f, 300f, 24f);
            theirs.style.letterSpacing = 6f;
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < LoadingStudio.PerTeam; i++)
                {
                    var parent = side == 0 ? clashLeft : clashRight;
                    // R976: behind each piece its reflection, then its contact shadow
                    var mirror = new FigureMirror();
                    RPlace(mirror, 0f, 0f, 0f, 0f);
                    parent.Add(mirror);
                    clashMirrors[side].Add(mirror);
                    var shadow = new SoftOval(new Color(0f, 0f, 0f, .6f));
                    RPlace(shadow, 0f, 0f, 0f, 0f);
                    parent.Add(shadow);
                    clashShadows[side].Add(shadow);
                    // R624 11-13 (사용자 "마지막 경기 시작 부분 밑에 이거 지워주고"): no name chips under the pieces any more
                    var figure = RBox(parent, 0f, 0f, 10f, 10f);
                    // R976: standing on its box's foot whatever its shape (a wide queen used to float in the middle)
                    figure.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Bottom);
                    clashFigures[side].Add(figure);
                }
            clashCut = new SwordCut(new Vector2(SeamX(-12f), -12f), new Vector2(SeamX(732f), 732f), CutWide);
            RPlace(clashCut, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashCut);
            // R973 (시안 A): embers off the seam, over the halves and the cut
            clashEmbers = new SwordEmbers(new Vector2(SeamX(0f), 0f), new Vector2(SeamX(StageTall), StageTall));
            RPlace(clashEmbers, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashEmbers);
            clashFlash = RLayer(clashShake);
            clashFlash.style.backgroundColor = Flash;
            // the after-images first, so the sword itself is drawn over them; each sits with its tip on CutTop, turned
            // about its tip to point down the seam, and is moved along the seam
            var blade = Resources.Load<Texture2D>(ClashSwordPath);
            if (blade == null) Debug.LogWarning("[Loading] 결투 칼 그림이 없습니다: Resources/" + ClashSwordPath);
            var down = CutDir;
            for (int k = 0; k <= GhostBack.Length; k++)
            {
                var e = RBox(clashShake, CutTop.x - BladeLong, CutTop.y - BladeTall / 2f, BladeLong, BladeTall);
                RStretch(e, blade);
                e.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(50f), 0f);
                e.style.rotate = new Rotate(new Angle(Mathf.Atan2(down.y, down.x) * Mathf.Rad2Deg + BladeTilt, AngleUnit.Degree));
                e.style.opacity = 0f;
                if (k < GhostBack.Length) clashGhosts.Add(e);
                else clashSword = e;
            }
            for (int k = 0; k < SparkCount; k++)
            {
                var spark = RBox(clashShake, 0f, 0f, SparkLong(k), 3f);
                spark.style.backgroundColor = k % 3 == 0 ? Flash : Gold;
                spark.style.borderTopLeftRadius = spark.style.borderTopRightRadius = spark.style.borderBottomLeftRadius = spark.style.borderBottomRightRadius = 1.5f;
                spark.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f), 0f);
                spark.style.opacity = 0f;
                clashSparks.Add(spark);
            }
            clashVs = BigVs(clashShake, 250f);
            clashCoat = TextCoat.Apply(clashVs, StageWide, 200f, VsGloss, VsGlint, VsFrom, VsTo);
            clashTitle = BuildMatchAnnouncement(clashShake, Loc.T("소드 파이트"), 508f, 40f, false, Loc.T("결투 개시"), "");
            clashSub = RLabel(clashGroup, "", 15f, InkSoft, false);
            RPlace(clashSub, 0f, 684f, StageWide, 24f);
        }

        // ---------------------------------------------------------------- every frame

        void SyncSword(float now)
        {
            if (sword == null || screen == null) return;
            float t = State.SwordPick && !State.Matching ? State.Reveal : -1f;
            bool on = t >= 0f;
            if (on != swordShown)
            {
                swordShown = on;
                // R674: heard even with the window behind another (settings → 경기 잡힘 알림음).
                if (on) ScreenOverlay.MatchFound();
                sword.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                var hidden = on ? new StyleEnum<Visibility>(Visibility.Hidden) : new StyleEnum<Visibility>(StyleKeyword.Null);
                foreach (var e in swordHides) e.style.visibility = hidden;
                SoftenStage(swordStage, on);   // R683: the same soft, grey study as the course reveal
            }
            if (!on) { swordClosedAt = -1f; swordScreen = -1; SyncSwordSound(-1f); return; }
            FitBox(swordBox);
            swordDim.style.opacity = Eo3(Ph(t, 0f, .2f));
            Sides(sideUs, sideThem);

            var stage = SwordPickDraft.StageAt(t, State.SwordAllPicked);
            if (stage == SwordPickDraft.Stage.Closed && swordClosedAt < 0f) swordClosedAt = Mathf.Min(t, (float)SwordPickDraft.CloseAt);
            float u = swordClosedAt >= 0f ? t - swordClosedAt : -1f;
            int which = stage == SwordPickDraft.Stage.Found ? 0 : stage == SwordPickDraft.Stage.Picking ? 1 : u < TeamSeconds ? 2 : 3;
            if (which != swordScreen)
            {
                swordScreen = which;
                foundGroup.style.display = which == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                pickGroup.style.display = which == 1 ? DisplayStyle.Flex : DisplayStyle.None;
                teamGroup.style.display = which == 2 ? DisplayStyle.Flex : DisplayStyle.None;
                clashGroup.style.display = which == 3 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            switch (which)
            {
                case 0: SyncFound(t); break;
                case 1: SyncPick(t - (float)SwordPickDraft.FoundSeconds, t); break;
                case 2: SyncTeam(u); break;
                default: SyncClash(u - TeamSeconds); break;
            }
            // R977: the clash's 3D pieces drawn ahead, one a frame, while the earlier screens play (ours first: our picks
            // are known; theirs are shown for the first time at the clash, so every piece they might hold)
            if (which < 3 && t > .5f)
            {
                int myTeam = MyTeam();
                if (clashModels.Warm(SwordMatchRules.Pickable, myTeam, true)) clashModels.Warm(SwordMatchRules.Pickable, 1 - myTeam, false);
            }
            // R631: the screen's sound (LoadingScreenView.SwordPickSound.cs)
            SyncSwordSound(t);
        }

        void FitBox(VisualElement box)
        {
            float w = screen.layout.width, h = screen.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
            float k = Mathf.Min(w / StageWide, h / StageTall);
            box.style.left = (w - StageWide * k) / 2f;
            box.style.top = (h - StageTall * k) / 2f;
            box.style.scale = new Scale(new Vector2(k, k));
        }

        // The players on this PC's side (this PC's own first) and the others, as indexes into State's lists.
        void Sides(List<int> ours, List<int> theirs)
        {
            ours.Clear();
            theirs.Clear();
            int myTeam = MyTeam();
            if (State.Me >= 0 && State.Me < State.Teams.Count) ours.Add(State.Me);
            for (int i = 0; i < State.Teams.Count; i++)
            {
                if (i == State.Me) continue;
                if (State.Teams[i] == myTeam) ours.Add(i); else theirs.Add(i);
            }
        }

        int MyTeam() => State.Me >= 0 && State.Me < State.Teams.Count ? State.Teams[State.Me] : 0;

        PieceKind PickOf(int i) => i >= 0 && i < State.Picks.Count ? State.Picks[i] : PieceKind.Pawn;

        static void Text(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }

        void SyncFound(float t)
        {
            SyncMatchAnnouncement(foundTitle, t - .1f);
            foundInfo.style.opacity = Ph(t, .2f, .25f);
            // R640: the "떨어뜨리고 빼앗기" subtitle is gone (no steal any more), nothing in its place.
            Text(foundSize, Mathf.Max(1, sideUs.Count) + " VS " + Mathf.Max(1, sideThem.Count));
            int laid = sideUs.Count * 32 + sideThem.Count;
            if (laid != foundLaid)
            {
                foundLaid = laid;
                LayFound(0, sideUs.Count);
                LayFound(1, sideThem.Count);
            }
            int myTeam = MyTeam();
            float banner = Eo3(Ph(t, .1f, .3f));
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? sideUs : sideThem;
                foundHeads[side].style.translate = new Translate((side == 0 ? -1f : 1f) * 30f * (1f - banner), 0f);
                foundHeads[side].style.opacity = banner;
                Text(foundCounts[side], Loc.F("{0}명", list.Count));
                string icon = (side == 0 ? myTeam : 1 - myTeam) == 0 ? "Pawn_White" : "Pawn_Black";
                var cards = foundCards[side];
                for (int k = 0; k < cards.Count; k++)
                {
                    var card = cards[k];
                    bool shown = k < list.Count;
                    card.Root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!shown) continue;
                    int i = list[k];
                    bool me = i == State.Me;
                    Text(card.Name, i < State.Names.Count ? State.Names[i] : "");
                    string tag = me ? Loc.T("나") : i < State.Bots.Count && State.Bots[i] ? Loc.T("봇") : Loc.T("플레이어");
                    if (i == State.Manager) tag += " · " + Loc.T("방장");
                    Text(card.Tag, tag);
                    card.Tag.style.color = me ? Ivory : Gold;
                    card.Edge.Set(me ? Ivory : Color.black);
                    // R645 (사용자 "실제 스팀 아이콘으로"): a player's Steam picture in the pawn's place, full strength and
                    // filling the square, in a thin brass frame; a bot (or a picture Steam has not sent yet) keeps the pawn.
                    var face = i < State.Faces.Count ? State.Faces[i] : null;
                    string look = face != null ? "face:" + face.GetInstanceID() : icon;
                    if (card.Icon != look)
                    {
                        card.Icon = look;
                        var texture = face != null ? face : Icon(icon);
                        card.Emblem.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
                        card.Emblem.style.backgroundSize = new BackgroundSize(face != null ? BackgroundSizeType.Cover : BackgroundSizeType.Contain);
                        card.Emblem.style.opacity = face != null ? 1f : .45f;
                        float frame = face != null ? 2f : 0f;
                        card.Emblem.style.borderTopWidth = frame; card.Emblem.style.borderBottomWidth = frame;
                        card.Emblem.style.borderLeftWidth = frame; card.Emblem.style.borderRightWidth = frame;
                        var rim = me ? Ivory : Brass;
                        card.Emblem.style.borderTopColor = rim; card.Emblem.style.borderBottomColor = rim;
                        card.Emblem.style.borderLeftColor = rim; card.Emblem.style.borderRightColor = rim;
                        float round = face != null ? 6f : 0f;
                        card.Emblem.style.borderTopLeftRadius = round; card.Emblem.style.borderTopRightRadius = round;
                        card.Emblem.style.borderBottomLeftRadius = round; card.Emblem.style.borderBottomRightRadius = round;
                    }
                    // drops in, lands (with the plate sound) with a flash, then a light sweeps across it
                    float a = FoundPlateAt + FoundPlateStep * k, land = a + PlateSlide;
                    card.Root.style.translate = new Translate(0f, -50f * (1f - Eo3(Ph(t, a, PlateSlide))));
                    card.Root.style.opacity = Ph(t, a, .1f);
                    card.Flash.style.opacity = t < land ? 0f : .08f * GameSettings.FlashScale * (1f - Ph(t, land, .16f));
                    float sweep = Ph(t, land + .05f, .4f);
                    card.Face.SliceAt(-80f + (card.Wide + 160f) * sweep, sweep > 0f && sweep < 1f ? 1f : 0f);
                }
            }
            float vs = Ph(t, FoundVsAt, .18f);
            foundVs.style.opacity = Ph(t, FoundVsAt, .06f);
            float scale = FoundVsScale * (1f + 1.4f * (1f - Eo3(vs)));
            foundVs.style.scale = new Scale(new Vector2(scale, scale));
            foundCoat.Sync(t - (FoundVsAt + .3f));
            var shake = Shake(t - (FoundVsAt + .18f), 10f, .2f, 2);
            foundGroup.style.translate = new Translate(shake.x, shake.y);
            // the three squares fill one after another across the whole screen (SwordPickDraft.FoundSeconds)
            float step = (float)SwordPickDraft.FoundSeconds / Mathf.Max(1, foundSquares.Count);
            for (int k = 0; k < foundSquares.Count; k++) foundSquares[k].BarFill(Ph(t, k * step, step));
        }

        // R637 one side's cards for `n` players: as wide as fit (at most CardWideMax), the first nearest the VS; inside, the
        // pawn above and the name and tag in the darker band at the foot, each nudged along the card's slant.
        void LayFound(int side, int n)
        {
            n = Mathf.Clamp(n, 1, LoadingStudio.PerTeam);
            float w = Mathf.Min(CardWideMax, (LineupWide - (n - 1) * LineupGap) / n), h = LineupTall;
            float near = side == 0 ? StageWide / 2f - LineupMiddle / 2f : StageWide / 2f + LineupMiddle / 2f;
            bool small = n > 3;
            float zone = small ? 62f : 76f, emblemTop = 30f, emblem = Mathf.Min(w - 22f, h - zone - emblemTop - 18f);
            for (int k = 0; k < foundCards[side].Count; k++)
            {
                var card = foundCards[side][k];
                card.Wide = w;
                float x = side == 0 ? near - (k + 1) * w - k * LineupGap : near + k * (w + LineupGap);
                RPlace(card.Root, x, LineupTop, w, h);
                card.Edge.Place(w, h);
                RPlace(card.Face, 0f, 0f, w, h);
                RPlace(card.Flash, 0f, 0f, w, h);
                card.Face.Band(h - zone, NameZone);
                card.Face.Bar(h - 6f, 6f, Brass);
                card.Face.BarFill(1f);
                card.Face.SliceLook(Mathf.Max(22f, w * .2f), 30f, -18f, new Color(1f, 1f, 1f, .08f));
                float emblemY = emblemTop + (h - zone - emblemTop - emblem) / 2f;
                RPlace(card.Emblem, (w - emblem) / 2f + Slant(emblemY + emblem / 2f, h), emblemY, emblem, emblem);
                float nameY = h - zone + (small ? 8f : 10f), nameTall = small ? 24f : 30f;
                RPlace(card.Name, 8f + Slant(nameY + nameTall / 2f, h), nameY, w - 16f, nameTall);
                card.Name.style.fontSize = small ? 15f : 20f;
                float tagY = h - (small ? 26f : 32f);
                RPlace(card.Tag, 8f + Slant(tagY + 9f, h), tagY, w - 16f, 18f);
                card.Tag.style.fontSize = small ? 11f : 13f;
            }
        }

        // how far the middle of a CardLean card sits from the box's middle at height y
        static float Slant(float y, float h) => CardLean * (.5f - y / h);

        void SyncPick(float t, float since)
        {
            SyncMatchAnnouncement(pickTitle, t);
            double left = SwordPickDraft.Left(since);
            Text(pickClock, Mathf.CeilToInt((float)left).ToString());
            pickTimer.BarFill((float)(left / SwordPickDraft.PickSeconds));

            var mine = PickOf(State.Me);
            if (mine != PieceKind.Pawn) { swordAsked = null; swordMarked = null; }
            for (int k = 1; k < sideUs.Count; k++)
            {
                var p = PickOf(sideUs[k]);
                // a teammate holds the piece first: the card frees for another pick
                if (swordAsked.HasValue && p == swordAsked.Value) swordAsked = null;
                if (swordMarked.HasValue && p == swordMarked.Value) swordMarked = null;
            }

            for (int i = 0; i < pickCards.Count; i++)
            {
                var card = pickCards[i];
                string holder = Holder(card.Piece);
                bool taken = holder != null, isMine = mine == card.Piece;
                bool pending = mine == PieceKind.Pawn && swordAsked.HasValue && swordAsked.Value == card.Piece;
                bool marked = mine == PieceKind.Pawn && !pending && swordMarked.HasValue && swordMarked.Value == card.Piece;
                bool off = taken || (mine != PieceKind.Pawn && !isMine);
                card.Face.SetFill(isMine ? CardMine : marked || pending ? CardMarked : CardFace);
                card.Edge.Set(isMine ? Ivory : marked || pending ? Brass : Color.black);
                card.Face.BarFill(isMine ? 1f : pending ? .7f : marked ? .35f : 0f);
                Text(card.Tag, taken ? Loc.F("{0} 선택", holder) : isMine ? Loc.T("확정") : pending ? Loc.T("보내는 중") : marked ? Loc.T("선택됨") : "");
                card.Tag.style.color = isMine || taken ? Ivory : Gold;
                float a = .05f * i, lift = isMine ? -14f : marked || pending ? -10f : 0f;
                card.Root.style.translate = new Translate(0f, 60f * (1f - Eo3(Ph(t, a, .3f))) + lift);
                card.Root.style.opacity = Ph(t, a, .12f) * (off ? .64f : 1f);
                SetPortrait(card.Figure, ref card.FigureKey, card.Piece);
            }

            for (int k = 0; k < pickChips.Count; k++)
            {
                var chip = pickChips[k];
                bool shown = k < sideUs.Count;
                chip.Face.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) continue;
                int e = sideUs[k];
                var p = PickOf(e);
                bool bot = e < State.Bots.Count && State.Bots[e];
                string who = e == State.Me ? Loc.T("나") : e < State.Names.Count ? State.Names[e] : "";
                Text(chip.Text, who + " · " + (p != PieceKind.Pawn ? Loc.T(ChessPieces.Name(p)) : bot ? Loc.T("자동") : Loc.T("고르는 중")));
                chip.Face.SetFill(e == State.Me ? Ivory : CardFace);
                chip.Text.style.color = e == State.Me ? Ebony : p != PieceKind.Pawn ? Ivory : InkSoft;
            }

            bool canConfirm = mine == PieceKind.Pawn && !swordAsked.HasValue && swordMarked.HasValue;
            pickConfirm.style.display = canConfirm ? DisplayStyle.Flex : DisplayStyle.None;
            // R645 (11-14, 사용자 "너무 에디터 느낌 … 실제 게임에서 문구를 넣어줘, 필요 없으면 삭제"): short game lines, no
            // instructions - the cards and the confirm button already show how to pick.
            Text(pickHint, mine != PieceKind.Pawn ? Loc.T("팀원 대기 중")
                         : swordAsked.HasValue ? Loc.T("확정 중")
                         : swordMarked.HasValue ? Loc.T("두 번 클릭하거나 Enter로 확정하세요.")
                : Loc.T("기물을 클릭하거나 숫자 1~5로 선택하세요."));
            if (!Hiding) SwordKeys();
        }

        // The teammate (name) holding this piece now, null for none.
        string Holder(PieceKind piece)
        {
            for (int k = 1; k < sideUs.Count; k++)
            {
                int e = sideUs[k];
                if (PickOf(e) == piece) return e < State.Names.Count ? State.Names[e] : "";
            }
            return null;
        }

        void SwordKeys()
        {
            if (ChatBox.KeysHeld || GameMenu.IsOpen || SettingsWindow.IsOpen) return;
            var pieces = SwordMatchRules.Pickable;
            for (int i = 0; i < pieces.Length; i++)
                if (KeyDown(KeyCode.Alpha1 + i) || KeyDown(KeyCode.Keypad1 + i)) MarkPiece(pieces[i]);
            if (swordMarked.HasValue && (KeyDown(KeyCode.Space) || KeyDown(KeyCode.Return) || KeyDown(KeyCode.KeypadEnter)))
                ConfirmPiece(swordMarked.Value);
        }

        static bool KeyDown(KeyCode key)
        {
            try { return Input.GetKeyDown(key); }
            catch (InvalidOperationException) { return false; }
        }

        bool PickOpen => swordScreen == 1 && !Hiding && PickOf(State.Me) == PieceKind.Pawn && !swordAsked.HasValue;

        void MarkPiece(PieceKind piece)
        {
            if (!PickOpen || Holder(piece) != null) return;
            if (swordMarked != piece) SwordMark(false);
            swordMarked = piece;
        }

        void ConfirmPiece(PieceKind piece)
        {
            if (!PickOpen || Holder(piece) != null) return;
            swordMarked = piece;
            swordAsked = piece;
            SwordMark(true);
            SwordPickRequested?.Invoke(piece);
        }

        void SyncTeam(float u)
        {
            teamTitle.style.translate = new Translate(-700f * (1f - EoBack(Ph(u, 0f, .24f))), 0f);
            int n = Mathf.Min(sideUs.Count, teamCards.Count);
            const float bigW = 260f, bigH = 400f;
            float gap = n <= 3 ? 40f : 24f;
            float w = n <= 1 ? 220f : Mathf.Min(220f, (1180f - bigW - gap * (n - 1)) / (n - 1)), h = w * 360f / 220f;
            float total = bigW + (n - 1) * (w + gap), x = (StageWide - total) / 2f;
            for (int k = 0; k < teamCards.Count; k++)
            {
                var card = teamCards[k];
                bool shown = k < n;
                card.Root.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (!shown) continue;
                int e = sideUs[k];
                bool me = e == State.Me;
                float cw = me ? bigW : w, ch = me ? bigH : h, top = me ? 140f : 140f + (bigH - ch) / 2f;
                RPlace(card.Root, x, top, cw, ch);
                card.Edge.Place(cw, ch);
                RPlace(card.Face, 0f, 0f, cw, ch);
                card.Face.Bar(ch - 8f, 8f, Brass);
                card.Face.BarFill(1f);
                card.Edge.Set(me ? Ivory : Color.black);
                card.Face.SetFill(me ? CardMine : CardFace);
                x += cw + gap;

                var piece = PickOf(e);
                Text(card.Owner, me ? Loc.T("나") : e < State.Names.Count ? State.Names[e] : "");
                RPlace(card.Owner, 24f, 12f, cw - 40f, 22f);
                // R972 (사용자 "소드 파이트에서 자동배정 이라는 문구 빼주고"): the "자동 배정" tag never shows; a drawn piece
                // looks like a chosen one
                card.Tag.style.display = DisplayStyle.None;
                RPlace(card.Tag, cw - 96f, 12f, 76f, 22f);
                float fig = cw * .72f;
                RPlace(card.Figure, (cw - fig) / 2f, 40f, fig, fig);
                SetPortrait(card.Figure, ref card.FigureKey, piece);
                Text(card.Name, piece != PieceKind.Pawn ? Loc.T(ChessPieces.Name(piece)) : "");
                card.Name.style.fontSize = me ? 38f : 30f;
                RPlace(card.Name, 0f, 44f + fig, cw, 46f);
                Text(card.Skill, me && piece != PieceKind.Pawn ? "F " + Loc.T(SwordSkillNames.Skill(piece)) + " · E " + Loc.T(SwordSkillNames.Edge(piece)) : "");
                RPlace(card.Skill, 0f, 94f + fig, cw, 22f);

                float a = .07f * k;
                card.Root.style.translate = new Translate(0f, 50f * (1f - Eo3(Ph(u, a, .3f))) + (me ? -12f : 0f));
                card.Root.style.opacity = Ph(u, a, .12f);
            }
            Text(teamLoad, string.IsNullOrEmpty(State.Step) ? Loc.T("경기장을 불러오는 중") : State.Step);
            Text(teamPercent, State.Percent + "%");
            teamBar.BarFill(Mathf.Clamp01(State.Percent / 100f));
        }

        void SyncClash(float c)
        {
            var down = CutDir;
            var across = new Vector2(down.y, -down.x);   // from our half into theirs
            float tip = SwingTip(c), cutEnd = ClashHit + CutLength * .5f / SwingSpeed;
            float meet = EoBack(Ph(c, 0f, ClashMeet));
            float slip = Eo3(Ph(c, cutEnd, .3f));
            var part = down * (CutSlip * slip) - across * (CutPart * slip);
            clashLeft.style.translate = new Translate(-StageWide * (1f - meet) + part.x, part.y);
            clashRight.style.translate = new Translate(StageWide * (1f - meet) - part.x, -part.y);
            int myTeam = MyTeam();
            // R976: the floors, walls and fog follow where the feet are, which moves with how many stand on each side
            DressClash(Mathf.Min(sideUs.Count, LoadingStudio.PerTeam), Mathf.Min(sideThem.Count, LoadingStudio.PerTeam));
            for (int side = 0; side < 2; side++)
            {
                var list = side == 0 ? sideUs : sideThem;
                int n = Mathf.Max(1, Mathf.Min(list.Count, LoadingStudio.PerTeam));
                for (int k = 0; k < clashFigures[side].Count; k++)
                {
                    var figure = clashFigures[side][k];
                    var mirror = clashMirrors[side][k];
                    var shadow = clashShadows[side][k];
                    bool shown = k < list.Count;
                    var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                    figure.style.display = mirror.style.display = shadow.style.display = display;
                    if (!shown) continue;
                    var at = FigureBox(side, n, k);
                    float s = at.width;
                    RPlace(figure, at.x, at.y, s, s);
                    float fade = 1f - .1f * k;
                    figure.style.opacity = mirror.style.opacity = shadow.style.opacity = fade;
                    var piece = PickOf(list[k]);
                    int team = side == 0 ? myTeam : 1 - myTeam;
                    string key = figure.userData as string ?? "";
                    // R977: the match's own 3D model (SwordClashFigures), else the chess icon as before
                    var model = clashModels.Get(piece, team, side == 0);
                    Texture shownPicture;
                    if (model != null)
                    {
                        string want = "3d " + piece + team + side;
                        if (key != want)
                        {
                            key = want;
                            figure.style.backgroundImage = new StyleBackground(Background.FromRenderTexture((RenderTexture)model));
                            figure.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                        }
                        shownPicture = model;
                    }
                    else
                    {
                        if (key.StartsWith("3d ")) key = "";
                        SetFigure(figure, ref key, piece, team);
                        shownPicture = key == "" ? null : Icon(key);
                    }
                    figure.userData = key;
                    // R976: its reflection on the board under its feet and a soft contact shadow at them
                    RPlace(mirror, at.x, at.yMax, s, s * FigureMirror.Reach);
                    mirror.Set(shownPicture, s);
                    RPlace(shadow, at.center.x - s * .42f, at.yMax - s * .07f, s * .84f, s * .14f);
                }
            }

            float hit = c - ClashHit, cooled = c - cutEnd;
            // the cut, measured from its own start 12 px above the stage
            clashCut.Set(tip + 12f / down.y, 1f - Ph(cooled, 0f, .35f));
            clashCut.style.opacity = cooled < .1f ? 1f : Mathf.Lerp(1f, .55f, Ph(cooled, .1f, .5f));
            // R973: a few embers as the halves meet, all of them once the sword has cut, and the seam's glow breathing
            float cutDone = Ph(cooled, 0f, .4f);
            clashEmbers.Set(c, Ph(c, ClashMeet, .5f) * Mathf.Lerp(.5f, 1f, cutDone), (.12f + .05f * Mathf.Sin(2.4f * c)) * cutDone);
            // R636: the project blends in linear light, where .1 already reads as a light flash (.55 washed the cut out)
            clashFlash.style.opacity = hit < 0f ? 0f : .1f * GameSettings.FlashScale * (1f - Ph(hit, 0f, .12f));
            bool flying = tip > SwingFrom && tip - BladeLong < CutLength + 20f;
            clashSword.style.opacity = flying ? 1f : 0f;
            clashSword.style.translate = new Translate(down.x * tip, down.y * tip);
            for (int k = 0; k < clashGhosts.Count; k++)
            {
                float back = tip - GhostBack[k];
                clashGhosts[k].style.opacity = flying && back > SwingFrom ? GhostAlpha[k] : 0f;
                clashGhosts[k].style.translate = new Translate(down.x * back, down.y * back);
            }
            for (int k = 0; k < clashSparks.Count; k++)
            {
                // spark k leaves the tip as it passes its own point on the seam, flies on with the blade and out to one
                // side, slows in the air and drops, and goes out
                float along = (.12f + .76f * ((k * 7) % SparkCount) / (SparkCount - 1f)) * CutLength;
                float age = c - (ClashHit + (along - CutLength * .5f) / SwingSpeed), life = .28f + .04f * (k % 4);
                var spark = clashSparks[k];
                if (age < 0f || age > life) { spark.style.opacity = 0f; continue; }
                var push = down * (260f + 90f * ((k * 5) % 4)) + across * ((k % 2 == 0 ? 1f : -1f) * (160f + 70f * ((k * 3) % 5)));
                float drag = Mathf.Exp(-6f * age);
                var at = CutTop + down * along + push * ((1f - drag) / 6f) + new Vector2(0f, 700f * age * age);
                var heading = push * drag + new Vector2(0f, 1400f * age);
                float len = SparkLong(k);
                spark.style.translate = new Translate(at.x - len / 2f, at.y - 1.5f);
                spark.style.rotate = new Rotate(new Angle(Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg, AngleUnit.Degree));
                spark.style.scale = new Scale(new Vector2(.35f + .65f * drag, 1f));
                spark.style.opacity = 1f - Mathf.Pow(age / life, 2f);
            }
            float vs = Ph(c, ClashVsAt, .2f);
            clashVs.style.opacity = Ph(c, ClashVsAt, .06f);
            float scale = 1f + 2.2f * (1f - Eo3(vs));
            clashVs.style.scale = new Scale(new Vector2(scale, scale));
            clashCoat.Sync(c - (ClashVsAt + .35f));
            SyncMatchAnnouncement(clashTitle, c - ClashTitleAt);
            var shake = Shake(hit, 14f, .25f, 3);
            clashShake.style.translate = new Translate(shake.x, shake.y);
            Text(clashSub, c >= ClashSeconds && !string.IsNullOrEmpty(State.Step) ? State.Step + "  ·  " + State.Percent + "%" : "");
        }

        // ---- the clash's stage (R976, 사용자 "좀 더 자연스럽게 보충 할 점" → "1~6 진행")
        //  1. a floor reaching past the seam and the screen's side (no cut edge in the middle of the screen),
        //  2. its far edge above the backmost feet, so the pieces stand on it, with a soft contact shadow at each,
        //  3. the two floors toned to about the same strength (theirs had been far brighter),
        //  4. the floor darkening toward its far edge (haze), so the sharp still sinks into the dark,
        //  5. each piece reflected faintly in the board under its feet (FigureMirror),
        //  6. the arena's far wall above the floor, dark: the window and its night sky behind ours, the book cases
        //     behind theirs.

        // Where piece k of a side n strong stands (a square box, its feet on the box's foot): ours bottom left, the first
        // (this PC's player) biggest and nearest, each further one smaller and a little further back (higher); theirs top
        // right, mirrored, hanging from ThemTop as before.
        const float UsFeet = 610f, UsBack = 14f, ThemTop = 70f, FigureEdge = 30f;
        const float FloorAspect = 1280f / 562f;
        // R978: how far under their front feet their floor takes to sink into the dark (and its tint a little less red)
        const float ThemFloorFade = 260f;
        static readonly Color[] FloorTint = { new Color(.62f, .74f, .95f, 1f), new Color(.72f, .5f, .47f, .78f) };
        static readonly Color[] WallTint = { new Color(.3f, .35f, .48f, .75f), new Color(.75f, .55f, .55f, .9f) };

        // R977: the 3D pieces are slimmer than the icons were (300 at most, 1.15 of an even share, .62 of a box apart):
        // bigger and closer, so a side still fills its half
        static Rect FigureBox(int side, int n, int k)
        {
            float size = Mathf.Min(330f, 640f / Mathf.Max(1, n) * 1.3f), step = size * .55f, s = size * (1f - .12f * k);
            float x = side == 0 ? FigureEdge + step * k : StageWide - FigureEdge - s - step * k;
            float y = side == 0 ? UsFeet - UsBack * k - s : ThemTop;
            return new Rect(x, y, s, s);
        }

        void DressClash(int nUs, int nThem)
        {
            nUs = Mathf.Max(1, nUs);
            nThem = Mathf.Max(1, nThem);
            int key = nUs * 16 + nThem;
            if (key == clashDressed) return;
            clashDressed = key;
            DressHalf(clashLeft, 0, nUs);
            DressHalf(clashRight, 1, nThem);
        }

        void DressHalf(SwordPoly half, int side, int n)
        {
            half.ClearDressing();
            bool us = side == 0;
            Rect front = FigureBox(side, n, 0), back = FigureBox(side, n, n - 1);
            float frontFeet = front.yMax, backFeet = back.yMax;
            float left = Mathf.Min(front.xMin, back.xMin), right = Mathf.Max(front.xMax, back.xMax), mid = (left + right) / 2f, wide = right - left;
            var tone = us ? SideUs : SideThem;

            // the floor: its far edge above the backmost feet; ours runs off the screen's foot, theirs goes on under
            // their feet and sinks into the dark slowly, darker and fainter over ThemFloorFade, its sides fading in a wide
            // oval. R978 (사용자 "흑팀 진영이 사진에서 색이 엄청 빨리 바뀌어 보여서 이질감"): it used to end in a tight
            // pool cleared 60 px under the front feet, bright red to the dark ground in about 40 px.
            float far = backFeet - (us ? 110f : 80f);
            var poolCentre = new Vector2(mid, frontFeet - 60f);
            var poolRadius = new Vector2(wide * .6f + 380f, ThemFloorFade + 120f);
            float floorEnd = us ? StageTall + 40f : frontFeet + ThemFloorFade;
            float reachDown = floorEnd - far;
            // from past the seam (where it is furthest in: at the floor's far edge for ours, its lowest point for theirs)
            // to past the screen's side, in the still's own shape, taller (and so wider, out past the screen) if it must
            // reach further down
            float x0 = us ? -60f : SeamX(floorEnd) - 60f, x1 = us ? SeamX(far) + 60f : StageWide + 60f;
            float w = x1 - x0, h = w / FloorAspect;
            if (h < reachDown)
            {
                h = reachDown;
                w = h * FloorAspect;
                if (us) x0 = x1 - w;
            }

            // the far wall first, behind it: from above the screen down to just past the floor's far edge, fading out
            // into the floor's own fade-in
            var wall = arenaWall[side];
            if (wall != null)
            {
                float top = -40f, bottom = far + 40f;
                float wx0 = us ? -60f : SeamX(bottom) - 60f, wx1 = us ? SeamX(top) + 60f : StageWide + 60f;
                half.Photo(wall, new Rect(wx0, top, wx1 - wx0, bottom - top), CoverUv(wall, wx1 - wx0, bottom - top), WallTint[side],
                           top, top + 240f, far - 40f, bottom);
            }
            var floor = arenaFloor[side];
            if (floor != null)
            {
                half.Photo(floor, new Rect(x0, far, w, h), new Rect(0f, 0f, 1f, 1f), FloorTint[side], far, far + 90f,
                           us ? 0f : frontFeet + 10f, us ? 0f : floorEnd, (frontFeet - far) * 1.1f);
                if (!us)
                {
                    half.PhotoPool(poolCentre, poolRadius);
                    // darker as it comes nearer, so it meets the ground's own dark red rather than a bright edge (to about
                    // the ground's own level: darker still, its walnut squares went under the ground and made a band)
                    half.PhotoDark(frontFeet + 20f, ThemFloorFade * .9f, .55f);
                }
            }
            else
                half.Floor(mid, far + 20f, us ? StageTall + 50f : floorEnd, Mathf.Max(80f, wide / 4f), 6,
                           us ? new Color(UsLight.r, UsLight.g, UsLight.b, .10f) : new Color(Gold.r, Gold.g, Gold.b, .09f), !us);

            // the team's fog: a wide faint one round the pieces and a low strong one at their feet
            half.Fog(new Vector2(mid, frontFeet - front.height * .45f), new Vector2(wide * .8f + 80f, front.height * .9f), new Color(tone.r, tone.g, tone.b, .10f));
            // (theirs lower, deeper and fainter since R978, a soft glow under the floor's long fade rather than a band)
            if (us) half.Fog(new Vector2(mid, frontFeet + 10f), new Vector2(wide * .7f + 60f, 90f), new Color(tone.r, tone.g, tone.b, .26f));
            else half.Fog(new Vector2(mid, frontFeet + 40f), new Vector2(wide * .8f + 160f, 190f), new Color(tone.r, tone.g, tone.b, .16f));
        }

        // the middle part of `image` (0..1, v up) with the shape of w x h, so it covers that box without stretching
        static Rect CoverUv(Texture image, float w, float h)
        {
            float shape = (float)image.width / Mathf.Max(1, image.height), want = w / Mathf.Max(1f, h);
            if (want < shape)
            {
                float u = want / shape;
                return new Rect((1f - u) / 2f, 0f, u, 1f);
            }
            float v = shape / want;
            return new Rect(0f, (1f - v) / 2f, 1f, v);
        }

        // R976: a piece's reflection in the polished board: its icon upside down under its feet, Alpha at the feet and
        // clear Reach of its height below, fitted like the icon itself (contain, standing on the box's foot).
        sealed class FigureMirror : VisualElement
        {
            public const float Reach = .45f;
            const float Alpha = .16f;
            Texture image;
            float figure;

            public FigureMirror()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(Texture value, float size)
            {
                if (value == image && Mathf.Abs(size - figure) < .01f) return;
                image = value;
                figure = size;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                if (image == null || figure <= 0f || image.height <= 0) return;
                float shape = (float)image.width / image.height;
                float w = shape >= 1f ? figure : figure * shape, h = shape >= 1f ? figure / shape : figure;
                float x0 = (figure - w) / 2f, reach = h * Reach;
                var mesh = context.Allocate(4, 6, image);
                var r = mesh.uvRegion;
                Color32 near = new Color(1f, 1f, 1f, Alpha), gone = new Color(1f, 1f, 1f, 0f);
                // the texture's foot (v = 0) at the feet, its rows going up as the reflection goes down
                float v = r.y + Reach * r.height;
                mesh.SetNextVertex(new Vertex { position = new Vector3(x0, 0f, Vertex.nearZ), tint = near, uv = new Vector2(r.x, r.y) });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x0 + w, 0f, Vertex.nearZ), tint = near, uv = new Vector2(r.xMax, r.y) });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x0 + w, reach, Vertex.nearZ), tint = gone, uv = new Vector2(r.xMax, v) });
                mesh.SetNextVertex(new Vertex { position = new Vector3(x0, reach, Vertex.nearZ), tint = gone, uv = new Vector2(r.x, v) });
                mesh.SetNextIndex(0);
                mesh.SetNextIndex(1);
                mesh.SetNextIndex(2);
                mesh.SetNextIndex(0);
                mesh.SetNextIndex(2);
                mesh.SetNextIndex(3);
            }
        }

        // R976: a soft oval filling its box, `color` at the middle easing to clear at the rim (a contact shadow).
        sealed class SoftOval : VisualElement
        {
            const int Segments = 28;
            readonly Color color;

            public SoftOval(Color color)
            {
                this.color = color;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
                var centre = new Vector2(w / 2f, h / 2f);
                Color32 full = color, half = color, clear = color;
                half.a = (byte)(color.a * 255f * .45f);
                clear.a = 0;
                // the middle, a ring at half the radius, the rim
                var mesh = context.Allocate(1 + 2 * Segments, Segments * 9);
                mesh.SetNextVertex(new Vertex { position = new Vector3(centre.x, centre.y, Vertex.nearZ), tint = full });
                for (int ring = 1; ring <= 2; ring++)
                    for (int k = 0; k < Segments; k++)
                    {
                        float a = k * Mathf.PI * 2f / Segments, r = ring == 1 ? .5f : 1f;
                        var p = centre + new Vector2(Mathf.Cos(a) * w / 2f * r, Mathf.Sin(a) * h / 2f * r);
                        mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = ring == 1 ? half : clear });
                    }
                for (int k = 0; k < Segments; k++)
                {
                    ushort i0 = (ushort)(1 + k), i1 = (ushort)(1 + (k + 1) % Segments), o0 = (ushort)(1 + Segments + k), o1 = (ushort)(1 + Segments + (k + 1) % Segments);
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(i1);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i1);
                }
            }
        }

        const string IconFolder = "Loading/ChessIcons/";
        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        // A piece's chess icon on an element (white for the white team, black for the black), set only when it changes.
        // Draft portraits match the illustrated codex. The clash keeps its actual team figures.
        static void SetPortrait(VisualElement element, ref string key, PieceKind piece)
        {
            string id = piece == PieceKind.King ? "piece5" : piece == PieceKind.Queen ? "piece4"
                : piece == PieceKind.Bishop ? "piece3" : piece == PieceKind.Knight ? "piece2"
                : piece == PieceKind.Rook ? "piece1" : "piece0";
            if (key == id) return;
            key = id;
            element.style.backgroundImage = new StyleBackground(LobbyArt.Court(id));
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }

        static void SetFigure(VisualElement element, ref string key, PieceKind piece, int team)
        {
            string want = piece == PieceKind.Pawn ? "" : piece + (team == 0 ? "_White" : "_Black");
            if (key == want) return;
            key = want;
            var texture = want == "" ? null : Icon(want);
            element.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
        }

        static Texture2D Icon(string name)
        {
            if (!icons.TryGetValue(name, out var texture) || texture == null)
            {
                texture = Resources.Load<Texture2D>(IconFolder + name);
                if (texture == null) Debug.LogWarning("[Loading] 기물 아이콘이 없습니다: Resources/" + IconFolder + name);
                icons[name] = texture;
            }
            return texture;
        }

        void DisposeSword()
        {
            if (swordVignette != null) Destroy(swordVignette);
            clashModels.Dispose();
        }

        // ---- the cut (R636)

        static Vector2 CutDir => (CutBottom - CutTop).normalized;
        static float CutLength => (CutBottom - CutTop).magnitude;
        // where the seam crosses height y
        static float SeamX(float y) => CutTop.x + (CutBottom.x - CutTop.x) * (y - CutTop.y) / (CutBottom.y - CutTop.y);
        // how far down the seam the sword's tip is (stage pixels from CutTop): the middle of the screen at ClashHit
        static float SwingTip(float c) => CutLength * .5f + SwingSpeed * (c - ClashHit);
        static float SparkLong(int k) => 12f + 3f * (k % 4);

        // The gold cut, drawn from its start down to `reach` along the seam: gold, then over its last CutHot pixels
        // warming to white-hot at the tip by `heat`. Repainted only when either changes.
        sealed class SwordCut : VisualElement
        {
            readonly Vector2 from, along;
            readonly float length, half;
            float reach = -1f, heat = -1f;

            public SwordCut(Vector2 from, Vector2 to, float wide)
            {
                this.from = from;
                length = (to - from).magnitude;
                along = (to - from) / length;
                half = wide / 2f;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(float reachTo, float heatNow)
            {
                reachTo = Mathf.Clamp(reachTo, 0f, length);
                heatNow = Mathf.Clamp01(heatNow);
                if (Mathf.Abs(reachTo - reach) < .01f && Mathf.Abs(heatNow - heat) < .002f) return;
                reach = reachTo;
                heat = heatNow;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                if (reach <= 0f) return;
                var mesh = context.Allocate(6, 12);
                Station(mesh, 0f, Gold);
                Station(mesh, Mathf.Max(0f, reach - CutHot), Gold);
                Station(mesh, reach, Color.Lerp(Gold, Color.white, heat));
                // each stretch between two stations as two clockwise triangles
                for (int i = 0; i < 2; i++)
                {
                    int l = i * 2;
                    mesh.SetNextIndex((ushort)l);
                    mesh.SetNextIndex((ushort)(l + 1));
                    mesh.SetNextIndex((ushort)(l + 2));
                    mesh.SetNextIndex((ushort)(l + 1));
                    mesh.SetNextIndex((ushort)(l + 3));
                    mesh.SetNextIndex((ushort)(l + 2));
                }
            }

            void Station(MeshWriteData mesh, float at, Color color)
            {
                var p = from + along * at;
                Color32 tint = color;
                mesh.SetNextVertex(new Vertex { position = new Vector3(p.x - half, p.y, Vertex.nearZ), tint = tint });
                mesh.SetNextVertex(new Vertex { position = new Vector3(p.x + half, p.y, Vertex.nearZ), tint = tint });
            }
        }

        // A filled convex polygon (the clash's two halves), in the element's own pixels.
        // R973 (사용자 "A랑 D 섞어줘", 시안 D "체스판 바닥과 팀색 안개"): a half may also carry a chessboard floor seen in
        // perspective under its pieces (Floor) and low team-coloured fog (Fog), both cut to the half's own shape, so
        // neither crosses the seam. The half only ever moves (translate), so all of this is built once.
        sealed class SwordPoly : VisualElement
        {
            readonly Vector2[] points;
            readonly Color color;

            struct FloorSpec { public float Centre, Far, Near, Tile, Fade; public int Half; public Color Color; }
            struct FogSpec { public Vector2 Centre, Radius; public Color Color; }
            struct PhotoSpec { public Texture Image; public Rect Area, Uv; public Color Tint; public float ClearAbove, FullBelow, FadeFrom, ClearBelow, Haze, DarkFrom, DarkSpan, DarkFloor; public Vector2 PoolCentre, PoolRadius; }
            readonly List<FloorSpec> floors = new List<FloorSpec>();
            readonly List<FogSpec> fogs = new List<FogSpec>();
            readonly List<PhotoSpec> photos = new List<PhotoSpec>();
            // the photo being drawn (FillCut's texture mode)
            PhotoSpec photo;
            bool photoOn;

            // R975 (사용자 "바닥을 실제 소드파이트 경기장을 찍어서 합성하여"): part `uv` (0..1, v up) of a still of the real
            // arena laid over `area` (stage pixels), tinted, clear above y = `clearAbove` and at full strength below
            // `fullBelow`, cut to the half like the rest.
            public void Photo(Texture image, Rect area, Rect uv, Color tint, float clearAbove, float fullBelow, float fadeFrom = 0f, float clearBelow = 0f, float haze = 0f)
            {
                if (image == null) return;
                photos.Add(new PhotoSpec { Image = image, Area = area, Uv = uv, Tint = tint, ClearAbove = clearAbove, FullBelow = fullBelow, FadeFrom = fadeFrom, ClearBelow = clearBelow, Haze = haze });
                MarkDirtyRepaint();
            }

            static readonly List<Vector2> Piece = new List<Vector2>(12), Spare = new List<Vector2>(12);

            public SwordPoly(Color color, params Vector2[] points)
            {
                this.color = color;
                this.points = points;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            // A checkered floor centred on x = `centre`, its far edge at y = `far` and its near one at `near`, squares
            // `tile` wide at the near edge (.45 of that at the far one), `half` squares either side of the middle, every
            // other square in `color` (its alpha the strongest), fading out to the sides and toward the far edge, and
            // also toward the near edge when `fade` (a floor that ends on the screen rather than below it).
            public void Floor(float centre, float far, float near, float tile, int half, Color color, bool fade)
            {
                floors.Add(new FloorSpec { Centre = centre, Far = far, Near = near, Tile = tile, Half = half, Color = color, Fade = fade ? 1f : 0f });
                MarkDirtyRepaint();
            }

            // A soft oval of `color` (its alpha at the middle) round `centre`, clear at `radius`.
            const float HazeFloor = .3f;

            // R976: off with the floors, stills and fog (the clash places them anew when the sides' counts change)
            // R976: the last still fades out round an oval (`centre`, `radius`) instead of only from top to bottom.
            public void PhotoPool(Vector2 centre, Vector2 radius)
            {
                if (photos.Count == 0) return;
                var last = photos[photos.Count - 1];
                last.PoolCentre = centre;
                last.PoolRadius = radius;
                photos[photos.Count - 1] = last;
                MarkDirtyRepaint();
            }

            // R978: the last still darkens from y = `from` over `span` pixels down to `floor` of its brightness (a floor
            // coming nearer sinks into the dark ground instead of ending bright).
            public void PhotoDark(float from, float span, float floor)
            {
                if (photos.Count == 0) return;
                var last = photos[photos.Count - 1];
                last.DarkFrom = from;
                last.DarkSpan = span;
                last.DarkFloor = floor;
                photos[photos.Count - 1] = last;
                MarkDirtyRepaint();
            }

            public void ClearDressing()
            {
                photos.Clear();
                floors.Clear();
                fogs.Clear();
                MarkDirtyRepaint();
            }

            public void Fog(Vector2 centre, Vector2 radius, Color color)
            {
                fogs.Add(new FogSpec { Centre = centre, Radius = radius, Color = color });
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                int n = points.Length;
                if (n < 3) return;
                var mesh = context.Allocate(n, (n - 2) * 3);
                Color32 tint = color;
                for (int k = 0; k < n; k++)
                    mesh.SetNextVertex(new Vertex { position = new Vector3(points[k].x, points[k].y, Vertex.nearZ), tint = tint });
                for (int k = 1; k < n - 1; k++)
                {
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex((ushort)k);
                    mesh.SetNextIndex((ushort)(k + 1));
                }
                foreach (var f in photos) DrawPhoto(context, f);
                foreach (var f in floors) DrawFloor(context, f);
                foreach (var f in fogs) DrawFog(context, f);
            }

            const int PhotoCols = 18, PhotoRows = 20;

            // the still as a grid of cells (rows close enough that the fade, worked out per corner, runs smooth)
            void DrawPhoto(MeshGenerationContext context, PhotoSpec f)
            {
                photo = f;
                photoOn = true;
                float cw = f.Area.width / PhotoCols, ch = f.Area.height / PhotoRows;
                for (int j = 0; j < PhotoRows; j++)
                {
                    float y0 = f.Area.y + j * ch;
                    if (y0 + ch <= f.ClearAbove || (f.ClearBelow > f.FadeFrom && y0 >= f.ClearBelow)
                        || (f.PoolRadius.y > 0f && y0 >= f.PoolCentre.y + f.PoolRadius.y)) continue;
                    for (int i = 0; i < PhotoCols; i++)
                    {
                        float x0 = f.Area.x + i * cw;
                        Piece.Clear();
                        Piece.Add(new Vector2(x0, y0));
                        Piece.Add(new Vector2(x0 + cw, y0));
                        Piece.Add(new Vector2(x0 + cw, y0 + ch));
                        Piece.Add(new Vector2(x0, y0 + ch));
                        FillCut(context, f.Tint, Vector2.zero, Vector2.zero);
                    }
                }
                photoOn = false;
            }

            const int FloorRows = 7;

            void DrawFloor(MeshGenerationContext context, FloorSpec f)
            {
                for (int r = 0; r < FloorRows; r++)
                {
                    // rows crowd toward the far edge, and narrow
                    float d0 = Mathf.Pow(r / (float)FloorRows, 1.5f), d1 = Mathf.Pow((r + 1) / (float)FloorRows, 1.5f);
                    float y0 = Mathf.Lerp(f.Far, f.Near, d0), y1 = Mathf.Lerp(f.Far, f.Near, d1);
                    float w0 = f.Tile * Mathf.Lerp(.45f, 1f, d0), w1 = f.Tile * Mathf.Lerp(.45f, 1f, d1);
                    float depth = (r + .5f) / FloorRows;
                    float rowAlpha = Mathf.Lerp(.25f, 1f, depth) * (f.Fade > 0f ? Mathf.Sin(Mathf.PI * Mathf.Min(1f, depth * 1.15f)) : 1f);
                    for (int q = -f.Half; q < f.Half; q++)
                    {
                        if (((r + q) & 1) != 0) continue;
                        float side = Mathf.Abs(q + .5f) / f.Half;
                        float a = f.Color.a * rowAlpha * (1f - side * side);
                        if (a <= .002f) continue;
                        Piece.Clear();
                        Piece.Add(new Vector2(f.Centre + q * w0, y0));
                        Piece.Add(new Vector2(f.Centre + (q + 1) * w0, y0));
                        Piece.Add(new Vector2(f.Centre + (q + 1) * w1, y1));
                        Piece.Add(new Vector2(f.Centre + q * w1, y1));
                        var c = f.Color;
                        c.a = a;
                        FillCut(context, c, Vector2.zero, Vector2.zero);
                    }
                }
            }

            const int FogCells = 14;

            // the oval as a grid of cells, each cut to the half and shaded per corner by its distance from the middle
            void DrawFog(MeshGenerationContext context, FogSpec f)
            {
                var from = f.Centre - f.Radius;
                var cell = f.Radius * 2f / FogCells;
                for (int i = 0; i < FogCells; i++)
                    for (int j = 0; j < FogCells; j++)
                    {
                        var a = from + new Vector2(i * cell.x, j * cell.y);
                        Piece.Clear();
                        Piece.Add(a);
                        Piece.Add(a + new Vector2(cell.x, 0f));
                        Piece.Add(a + cell);
                        Piece.Add(a + new Vector2(0f, cell.y));
                        FillCut(context, f.Color, f.Centre, f.Radius);
                    }
            }

            // Piece cut to the half (Sutherland-Hodgman, both clockwise on screen) and filled in `c`; with a `radius`,
            // each corner's alpha falls off with its distance from `centre` (clear at the oval's edge).
            void FillCut(MeshGenerationContext context, Color c, Vector2 centre, Vector2 radius)
            {
                for (int e = 0; e < points.Length && Piece.Count > 0; e++)
                {
                    Vector2 a = points[e], b = points[(e + 1) % points.Length];
                    Spare.Clear();
                    for (int k = 0; k < Piece.Count; k++)
                    {
                        Vector2 p = Piece[k], q = Piece[(k + 1) % Piece.Count];
                        float sp = Side(a, b, p), sq = Side(a, b, q);
                        if (sp >= 0f) Spare.Add(p);
                        if ((sp >= 0f) != (sq >= 0f)) Spare.Add(Vector2.Lerp(p, q, sp / (sp - sq)));
                    }
                    Piece.Clear();
                    Piece.AddRange(Spare);
                }
                int n = Piece.Count;
                if (n < 3) return;
                bool soft = radius.x > 0f && radius.y > 0f;
                if (soft)
                {
                    // a cell wholly outside the oval adds nothing
                    bool any = false;
                    foreach (var p in Piece) if (FogAt(p, centre, radius) > 0f) { any = true; break; }
                    if (!any) return;
                }
                var mesh = photoOn ? context.Allocate(n, (n - 2) * 3, photo.Image) : context.Allocate(n, (n - 2) * 3);
                var region = mesh.uvRegion;
                for (int k = 0; k < n; k++)
                {
                    var p = Piece[k];
                    var tint = c;
                    var uv = Vector2.zero;
                    if (soft) tint.a *= FogAt(p, centre, radius);
                    if (photoOn)
                    {
                        float span = photo.FullBelow - photo.ClearAbove;
                        tint.a *= span > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p.y - photo.ClearAbove) / span)) : 1f;
                        // and, for a floor that ends on the screen, clear again from FadeFrom down to ClearBelow
                        float tail = photo.ClearBelow - photo.FadeFrom;
                        if (tail > 0f) tint.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p.y - photo.FadeFrom) / tail));
                        // R976: darker toward the far edge over Haze pixels (HazeFloor of its brightness there)
                        // R976: a pool of light round the pieces' feet: clear at the oval's rim, so the board ends in a
                        // curve rather than along one of its own rows
                        if (photo.PoolRadius.y > 0f) tint.a *= Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(FogAt(p, photo.PoolCentre, photo.PoolRadius)));
                        if (photo.DarkSpan > 0f)
                        {
                            float d = Mathf.Lerp(1f, photo.DarkFloor, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p.y - photo.DarkFrom) / photo.DarkSpan)));
                            tint.r *= d;
                            tint.g *= d;
                            tint.b *= d;
                        }
                        if (photo.Haze > 0f)
                        {
                            float b = Mathf.Lerp(HazeFloor, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p.y - photo.ClearAbove) / photo.Haze)));
                            tint.r *= b;
                            tint.g *= b;
                            tint.b *= b;
                        }
                        float u = photo.Uv.x + Mathf.Clamp01((p.x - photo.Area.x) / photo.Area.width) * photo.Uv.width;
                        float v = photo.Uv.y + (1f - Mathf.Clamp01((p.y - photo.Area.y) / photo.Area.height)) * photo.Uv.height;
                        uv = new Vector2(region.x + u * region.width, region.y + v * region.height);
                    }
                    mesh.SetNextVertex(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = tint, uv = uv });
                }
                for (int k = 1; k < n - 1; k++)
                {
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex((ushort)k);
                    mesh.SetNextIndex((ushort)(k + 1));
                }
            }

            static float FogAt(Vector2 p, Vector2 centre, Vector2 radius)
            {
                var d = (p - centre) / radius;
                float k = Mathf.Clamp01(1f - d.sqrMagnitude);
                return k * k;
            }

            static float Side(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
        }

        // R973 (사용자 "A랑 D 섞어줘", 시안 A "이음선 불씨"): once the halves have met, embers rise off the seam - small gold
        // to orange motes that drift up with a little sway, flicker and burn out, each one coming back at a fresh point
        // of the seam when it does - and once the sword has cut, a soft gold glow breathes along the seam. Worked out from
        // the clash's time alone (every PC the same), drawn feathered (RSlant.Feathered).
        sealed class SwordEmbers : VisualElement
        {
            const int Count = 70;
            const float GlowWide = 34f;
            static readonly Color Hot = MenuArt.Hex(0xffd88a), Warm = MenuArt.Hex(0xff9a3c);
            static readonly List<Vector2> Quad = new List<Vector2>(4);

            readonly Vector2 top, bottom;
            float time = -1f, amount, glow;

            public SwordEmbers(Vector2 top, Vector2 bottom)
            {
                this.top = top;
                this.bottom = bottom;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            // `amount`: how many of them are alight (0..1); `glow`: the seam glow's alpha.
            public void Set(float now, float amountNow, float glowNow)
            {
                if (amountNow <= 0f && amount <= 0f && glowNow <= 0f && glow <= 0f) return;
                time = now;
                amount = amountNow;
                glow = glowNow;
                MarkDirtyRepaint();
            }

            // a steady pseudo-random number in 0..1 for (i, j)
            static float Hash(int i, int j)
            {
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663) ^ 0x9e3779b9u;
                h ^= h >> 13;
                h *= 0x5bd1e995u;
                h ^= h >> 15;
                return (h & 0xffffff) / 16777216f;
            }

            void Draw(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f || time < 0f) return;
                float pixel = RSlant.PixelOf(this, w);
                var down = (bottom - top).normalized;
                var across = new Vector2(down.y, -down.x);

                // the seam glow: a band each side of the seam, clear at its outer edge
                if (glow > 0f)
                {
                    var g = Hot;
                    g.a = glow;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var mesh = context.Allocate(4, 6);
                        var clear = g;
                        clear.a = 0f;
                        var off = across * (GlowWide * side);
                        mesh.SetNextVertex(new Vertex { position = new Vector3(top.x, top.y, Vertex.nearZ), tint = g });
                        mesh.SetNextVertex(new Vertex { position = new Vector3(top.x + off.x, top.y + off.y, Vertex.nearZ), tint = clear });
                        mesh.SetNextVertex(new Vertex { position = new Vector3(bottom.x + off.x, bottom.y + off.y, Vertex.nearZ), tint = clear });
                        mesh.SetNextVertex(new Vertex { position = new Vector3(bottom.x, bottom.y, Vertex.nearZ), tint = g });
                        // either winding is drawn; two triangles of the quad
                        mesh.SetNextIndex(0);
                        mesh.SetNextIndex(1);
                        mesh.SetNextIndex(2);
                        mesh.SetNextIndex(0);
                        mesh.SetNextIndex(2);
                        mesh.SetNextIndex(3);
                    }
                }

                int alight = Mathf.RoundToInt(Count * Mathf.Clamp01(amount));
                for (int i = 0; i < alight; i++)
                {
                    float life = 1.4f + 1.2f * Hash(i, 1);
                    float t = time + life * Hash(i, 2);
                    int round = Mathf.FloorToInt(t / life);
                    float age = t / life - round;
                    // where on the seam this round's ember starts, and how it goes
                    var start = Vector2.Lerp(top, bottom, .04f + .92f * Hash(i, round * 3 + 7)) + across * ((Hash(i, round * 3 + 8) - .5f) * 16f);
                    float rise = (70f + 90f * Hash(i, 3)) * life * age;
                    float sway = Mathf.Sin(age * 6.3f * (1f + Hash(i, 4)) + i) * (6f + 10f * Hash(i, 5)) * age;
                    var p = start + new Vector2(sway + (Hash(i, 6) - .5f) * 40f * age, -rise);
                    float flicker = .7f + .3f * Mathf.Sin(time * (23f + 17f * Hash(i, 9)) + i * 1.7f);
                    float a = Mathf.Clamp01(age * 8f) * (1f - age) * (1f - age) * flicker;
                    if (a <= .01f) continue;
                    var c = Color.Lerp(Hot, Warm, Hash(i, 10) * .7f + age * .3f);
                    c.a = a;
                    float s = (1.2f + 1.6f * Hash(i, 11)) * (1f - .4f * age);
                    Quad.Clear();
                    Quad.Add(p + new Vector2(-s, -s));
                    Quad.Add(p + new Vector2(s, -s));
                    Quad.Add(p + new Vector2(s, s));
                    Quad.Add(p + new Vector2(-s, s));
                    RSlant.Feathered(context, Quad, c, null, w, h, null, pixel);
                }
            }
        }
    }
}

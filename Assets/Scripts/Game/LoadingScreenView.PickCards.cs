using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (2026-12-28, the user: "소드파이트 캐릭터 선택 창은 발로란트처럼 할 거야. 멋있는 캐릭터 3D 애니메이션이 캐릭터를 고를 때마다
    // 재생되도록"): ② of Sword Fight's screens, the 15 seconds to choose a piece. The piece marked plays its entrance in the middle
    // (LoadingScreenView.PickShow.cs); round it our team at the left, its name, sword and three skills at the right, the five pieces along the
    // foot and the one gold button. (R1147's five leaning cards are in git.)
    //
    // What a press does is as it was (MarkPiece, ConfirmPiece, SwordKeys in LoadingScreenView.SwordPick.cs): 1 to 5 or a press marks, the
    // button, Space, Enter or a double press confirms; a piece a teammate holds is closed. One is marked from the start, so that the stage
    // is never empty: the piece chosen last, or the first that is free. Until the player marks one, Space and Enter do nothing.
    //
    // ③, our team's pieces for the three seconds after: a leaning panel each (DuelPanel), this PC's own in gold in the middle.
    public sealed partial class LoadingScreenView
    {
        // the clock warms for the last of these
        const int PickLate = 5;
        static readonly string LastPickKey = SteamEdition.SavedKey("sword.pick.last");
        // The foot's row: a piece's place, the marked one's, and where their feet are; our team's rows; the words at the right.
        static readonly Vector2 TileSize = new Vector2(125f, 99f), TileMarked = new Vector2(141f, 113f);
        const float TileFoot = 697f, TileOpening = 16f, MateLeft = 41f, MateTop = 157f, MateWide = 262f, MateTall = 52f, MateStep = 62f, SideLeft = 914f, SideWide = 326f;

        static readonly Color HallShut = new Color32(191, 174, 152, 255), ClockSide = new Color32(150, 98, 34, 255), ClockLate = new Color32(210, 38, 18, 255), ClockLateSide = new Color32(255, 240, 210, 255);

        // One of our team at the left.
        sealed class PickMate
        {
            public VisualElement Root;
            public HexFace Face;
            public Label Name, State;
        }

        // One of the three skills of the piece on the stage.
        sealed class PickSkill
        {
            public VisualElement Root;
            public LeanPicture Picture;
            public Label Name, Line;
        }

        VisualElement pickGroup, pickTitle, pickHead, pickWords, pickBlade;
        SquaresBar pickTimer;
        Label pickClock, pickSize, pickName, pickSword;
        Button pickConfirm;
        readonly List<PickTile> pickTiles = new List<PickTile>();
        readonly List<PickMate> pickMates = new List<PickMate>();
        readonly PickSkill[] pickSkills = new PickSkill[SwordSkillNames.Keys.Length];
        PieceKind pickWordsOf = PieceKind.Pawn;
        float pickWordsAt, pickGoneAt = -1f;
        int pickSeconds = -1;
        float pickSecondAt;

        void BuildPick(VisualElement box)
        {
            pickGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            BuildPickScene(pickGroup);

            pickTitle = WoodTitle(pickGroup, Loc.T("기물 선택"));
            ModeTag(pickGroup, true, out pickSize);
            for (int i = 0; i < LoadingStudio.PerTeam; i++) pickMates.Add(BuildPickMate(pickGroup, i));

            pickHead = RBox(pickGroup, PickMiddle - 120f, 14f, 240f, 86f);
            pickClock = Headline(RLabel(pickHead, "", 60f, new Color32(255, 246, 226, 255), false));
            RPlace(pickClock, 0f, 0f, 240f, 64f);
            pickTimer = new SquaresBar();
            RPlace(pickTimer, 34f, 72f, 172f, 9f);
            pickHead.Add(pickTimer);

            pickWords = RBox(pickGroup, SideLeft, 128f, SideWide, 420f);
            pickName = Headline(Left(RLabel(pickWords, "", 86f, new Color32(255, 222, 122, 255), false)));
            RPlace(pickName, 0f, 0f, SideWide, 96f);
            pickName.style.textShadow = new TextShadow { offset = new Vector2(0f, 4f), blurRadius = 0f, color = new Color32(104, 62, 14, 255) };
            pickBlade = RBox(pickWords, 2f, 98f, SideWide, 20f);
            var mine = Bold(Left(RLabel(pickBlade, Loc.T("내 칼"), 12.5f, new Color32(255, 206, 104, 255), false)));
            mine.style.position = Position.Relative;
            pickSword = Bold(Left(RLabel(pickBlade, "", 12.5f, HallWhite, false)));
            pickSword.style.position = Position.Relative;
            pickSword.style.marginLeft = 8f;
            pickBlade.style.flexDirection = FlexDirection.Row;
            pickBlade.style.alignItems = Align.Center;
            for (int i = 0; i < pickSkills.Length; i++) pickSkills[i] = BuildPickSkill(pickWords, i);

            for (int i = 0; i < SwordMatchRules.Pickable.Length; i++) pickTiles.Add(BuildPickTile(i, SwordMatchRules.Pickable[i]));

            pickConfirm = Press("", "fb-gold pk-go", () => { if (swordMarked.HasValue) ConfirmPiece(swordMarked.Value); });
            pickGroup.Add(pickConfirm);
            AskEntranceSounds();
        }

        PickTile BuildPickTile(int index, PieceKind piece)
        {
            var tile = new PickTile(piece);
            pickGroup.Add(tile);
            tile.Name = Headline(RLabel(tile, Loc.T(ChessPieces.Name(piece)), 17f, HallWhite, false));
            tile.Name.style.textShadow = new TextShadow { offset = new Vector2(0f, 1.5f), blurRadius = 3f, color = new Color(0f, 0f, 0f, .9f) };
            tile.Holder = Bold(RLabel(tile, "", 11f, HallWhite, false));
            tile.Holder.style.textShadow = new TextShadow { offset = new Vector2(0f, 1f), blurRadius = 4f, color = Color.black };
            tile.Holder.style.overflow = Overflow.Hidden;
            tile.Holder.style.textOverflow = TextOverflow.Ellipsis;
            tile.Number = Text((index + 1).ToString(), "pk-num wn");
            tile.Add(tile.Number);
            tile.RegisterCallback<PointerEnterEvent>(_ => tile.Over = true);
            tile.RegisterCallback<PointerLeaveEvent>(_ => tile.Over = tile.Down = false);
            tile.RegisterCallback<PointerUpEvent>(_ => tile.Down = false);
            tile.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                tile.Down = PickOpen && Holder(piece) == null;
                // (R1237: by controller a second A on the card, however long after the first)
                bool again = GamePad.Showing && pickTouched && swordMarked == piece;
                MarkPiece(piece);
                if (e.clickCount >= 2 || again) ConfirmPiece(piece);
            });
            PadFocus.Mark(tile);
            PadFocus.First(tile, 8);
            return tile;
        }

        static PickMate BuildPickMate(VisualElement parent, int index)
        {
            var mate = new PickMate { Root = Box("pk-mate wn") };
            RPlace(mate.Root, MateLeft, MateTop + MateStep * index, MateWide, MateTall);
            parent.Add(mate.Root);
            mate.Face = new HexFace();
            RPlace(mate.Face, 14f, 6f, 41f, 37f);
            mate.Root.Add(mate.Face);
            mate.Root.Add(mate.Name = Text("", "pk-mate-name"));
            mate.Root.Add(mate.State = Text("", "pk-mate-state"));
            return mate;
        }

        static PickSkill BuildPickSkill(VisualElement parent, int index)
        {
            var skill = new PickSkill { Root = RBox(parent, 0f, 140f + 86f * index, SideWide, 78f) };
            skill.Picture = new LeanPicture { Zoom = 1.12f };
            RPlace(skill.Picture, 0f, 0f, 70f, 62f);
            skill.Root.Add(skill.Picture);
            string key = SwordSkillNames.Keys[index];
            skill.Root.Add(key == SwordSkillNames.RightClick ? Text(Loc.T(key), "pk-key pk-key-word wn") : Text(key, "pk-key wn"));
            skill.Name = Bold(Left(RLabel(skill.Root, "", 16f, HallWhite, false)));
            RPlace(skill.Name, 82f, 1f, SideWide - 82f, 22f);
            skill.Line = Left(RLabel(skill.Root, "", 12.5f, new Color32(236, 217, 184, 255), false));
            skill.Line.style.whiteSpace = WhiteSpace.Normal;
            skill.Line.style.unityTextAlign = TextAnchor.UpperLeft;
            RPlace(skill.Line, 82f, 25f, SideWide - 82f, 50f);
            return skill;
        }

        static void Round(VisualElement e, float radius)
            => e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;

        // `t`: since the pick opened; `since`: since the host started.
        void SyncPick(float t, float since)
        {
            Say(pickSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            bool watching = State.Me < 0;
            var mine = PickOf(State.Me);
            if (mine != PieceKind.Pawn) { swordAsked = null; swordMarked = null; }
            for (int k = 1; k < sideUs.Count; k++)
            {
                var p = PickOf(sideUs[k]);
                // a teammate holds the piece first: the row frees for another pick
                if (swordAsked.HasValue && p == swordAsked.Value) swordAsked = null;
                if (swordMarked.HasValue && p == swordMarked.Value) swordMarked = null;
            }
            if (!watching && mine == PieceKind.Pawn && !swordMarked.HasValue && !swordAsked.HasValue) swordMarked = FirstFree();
            // R1236: the time is nearly up: the piece marked is taken as confirmed (one a teammate has first gives way to the next free).
            if (!watching && SwordPickDraft.AutoConfirms(since) && swordMarked.HasValue) ConfirmPiece(swordMarked.Value);
            // the piece on the stage: ours once we have it, the one sent, the one marked; a spectator sees the last one chosen
            var open = watching ? LastChosen() : mine != PieceKind.Pawn ? mine : swordAsked ?? swordMarked ?? PieceKind.Pawn;
            bool sent = !watching && (mine != PieceKind.Pawn || swordAsked.HasValue);
            pickGoneAt = sent ? pickGoneAt < 0f ? t : pickGoneAt : -1f;
            SyncPickScene(t, open, sent);

            SyncPickClock(t, since);
            SyncPickWords(t, open);
            SyncPickTiles(t, open, mine, watching);
            SyncPickMates(t);

            // the one button: what it does now, or what is being waited for
            bool can = mine == PieceKind.Pawn && !swordAsked.HasValue && swordMarked.HasValue, done = mine != PieceKind.Pawn;
            Shown(pickConfirm, !watching);
            string say = done ? Loc.T("팀원 대기 중") : swordAsked.HasValue ? Loc.T("확정 중") : Loc.F("{0} 확정", Loc.T(ChessPieces.Name(open)));
            Say(pickConfirm, say);
            pickConfirm.EnableInClassList("fb-gold", !done);
            pickConfirm.EnableInClassList("fb-dark", done);
            pickConfirm.SetEnabled(can || done);
            pickConfirm.pickingMode = can ? PickingMode.Position : PickingMode.Ignore;
            pickConfirm.style.translate = new Translate(0f, 90f * (1f - EoBack(Ph(t, .22f, .32f))));
            if (!Hiding) SwordKeys();
        }

        PieceKind? FirstFree()
        {
            var last = (PieceKind)PlayerPrefs.GetInt(LastPickKey, (int)SwordMatchRules.Pickable[0]);
            if (System.Array.IndexOf(SwordMatchRules.Pickable, last) >= 0 && Holder(last) == null) return last;
            foreach (var piece in SwordMatchRules.Pickable) if (Holder(piece) == null) return piece;
            return null;
        }

        PieceKind LastChosen()
        {
            var shown = pickShown;
            foreach (int e in sideUs)
            {
                var p = PickOf(e);
                if (p != PieceKind.Pawn && !pickSeen.Contains(e)) { pickSeen.Add(e); shown = p; }
            }
            return shown == PieceKind.Pawn ? SwordMatchRules.Pickable[0] : shown;
        }

        readonly HashSet<int> pickSeen = new HashSet<int>();

        // The seconds left over a row of squares, each second landing with a small jump, warm for the last ones.
        void SyncPickClock(float t, float since)
        {
            double left = SwordPickDraft.Left(since);
            int seconds = Mathf.CeilToInt((float)left);
            if (seconds != pickSeconds) { pickSeconds = seconds; pickSecondAt = t; }
            Say(pickClock, seconds.ToString());
            bool late = seconds <= PickLate;
            pickClock.style.color = late ? ClockLate : ClashIvory;
            pickClock.style.textShadow = new TextShadow { offset = new Vector2(0f, 4f), blurRadius = 0f, color = late ? ClockLateSide : ClockSide };
            float jump = 1f + (late ? .2f : .1f) * (1f - Eo3(Ph(t, pickSecondAt, .22f)));
            pickClock.style.scale = new Scale(new Vector2(jump, jump));
            pickTimer.Share = Mathf.Clamp01((float)(left / SwordPickDraft.PickSeconds));
            pickHead.style.translate = new Translate(0f, -110f * (1f - EoBack(Ph(t, .06f, .3f))));
        }

        // The piece's name, the sword it carries and its three skills, coming in from the right with every piece.
        void SyncPickWords(float t, PieceKind open)
        {
            if (open != pickWordsOf || t < pickWordsAt)
            {
                pickWordsOf = open;
                pickWordsAt = t;
                bool piece = open != PieceKind.Pawn;
                for (int i = 0; i < pickSkills.Length; i++)
                {
                    var slot = SwordSkillNames.Slot(open, i);
                    pickSkills[i].Picture.Picture = piece ? CodexSkillMedia.SwordIcon(open, slot, MyTeam()) : null;
                    Say(pickSkills[i].Name, !piece ? "" : Loc.T(SwordSkillNames.Name(open, slot)));
                    Say(pickSkills[i].Line, !piece ? "" : Loc.T(SwordSkillNames.Line(open, slot)));
                }
            }
            SayFit(pickName, open == PieceKind.Pawn ? "" : Loc.T(ChessPieces.Name(open)), 86f, SideWide, 34f);
            int skin = SwordOf(State.Me, open);
            Shown(pickBlade, skin >= 0);
            if (skin >= 0) Say(pickSword, CourtCloset.Name(skin));
            float age = t - pickWordsAt;
            ComeIn(pickName, age, 0f, 48f);
            ComeIn(pickBlade, age, .05f, 44f);
            for (int i = 0; i < pickSkills.Length; i++) ComeIn(pickSkills[i].Root, age, .08f + .06f * i, 40f);
        }

        static void ComeIn(VisualElement e, float age, float from, float far)
        {
            float k = Ph(age, from, .24f);
            e.style.opacity = k;
            e.style.translate = new Translate(far * (1f - Eo3(k)), 0f);
        }

        void SyncPickTiles(float t, PieceKind open, PieceKind mine, bool watching)
        {
            float near = 1f - Mathf.Exp(-TileOpening * Time.unscaledDeltaTime), total = 0f;
            foreach (var tile in pickTiles)
            {
                float want = tile.Piece == open ? 1f : 0f;
                tile.On = Mathf.Abs(want - tile.On) < .004f ? want : Mathf.Lerp(tile.On, want, near);
                total += Mathf.Lerp(TileSize.x, TileMarked.x, tile.On);
            }
            float x = PickMiddle - total * .5f;
            int team = MyTeam();
            for (int i = 0; i < pickTiles.Count; i++)
            {
                var tile = pickTiles[i];
                Shown(tile, !watching);
                float w = Mathf.Lerp(TileSize.x, TileMarked.x, tile.On), h = Mathf.Lerp(TileSize.y, TileMarked.y, tile.On);
                RPlace(tile, x, TileFoot - h, w, h);
                x += w;
                string holder = Holder(tile.Piece);
                tile.Shut = holder != null;
                tile.Pushed = Mathf.Lerp(tile.Pushed, tile.Down ? 1f : 0f, 1f - Mathf.Exp(-(tile.Down ? 40f : 18f) * Time.unscaledDeltaTime));
                var still = swordStills.Get(tile.Piece, team, SwordOf(State.Me, tile.Piece));
                tile.Face(still?.Picture, still?.Head ?? default, team == 1);
                float down = tile.Pushed * PickTile.Give, lean = SlantPlate.Lean;
                RPlace(tile.Name, -h * lean * .42f, h - 27f + down, w, 24f);
                SayFit(tile.Name, tile.Name.text, Mathf.Lerp(17f, 20f, tile.On), w - 34f, 10f);
                tile.Name.style.color = tile.Shut ? HallShut : HallWhite;
                RPlace(tile.Holder, 18f, h * .34f + down, w - 36f, 18f);
                Say(tile.Holder, holder ?? "");
                RPlace(tile.Number, h * lean - 4f, -6f + down, 24f, 19f);
                tile.Number.EnableInClassList("pk-num-on", tile.On > .5f);
                // they rise one after the other, and go down once this PC has chosen
                float up = 160f * (1f - EoBack(Ph(t, .05f + .045f * i, .3f))), gone = pickGoneAt >= 0f ? Ph(t, pickGoneAt + .06f + .03f * Mathf.Abs(i - 2), .24f) : 0f;
                tile.style.translate = new Translate(0f, up + 170f * gone * gone);
                tile.style.visibility = gone >= 1f ? Visibility.Hidden : Visibility.Visible;
            }
        }

        void SyncPickMates(float t)
        {
            for (int k = 0; k < pickMates.Count; k++)
            {
                var mate = pickMates[k];
                Shown(mate.Root, k < sideUs.Count);
                if (k >= sideUs.Count) continue;
                int e = sideUs[k];
                bool me = e == State.Me, bot = e < State.Bots.Count && State.Bots[e];
                var piece = PickOf(e);
                bool done = piece != PieceKind.Pawn;
                SayFit(mate.Name, e < State.Names.Count ? State.Names[e] : "", 15f, MateWide - 92f, 10f);
                Say(mate.State, done ? Loc.T(ChessPieces.Name(piece)) : bot ? Loc.T("자동") : Loc.T("고르는 중"));
                mate.Root.EnableInClassList("pk-mate-me", me);
                mate.Root.EnableInClassList("pk-mate-done", done);
                // what a player has settled on; before that the picture of the one who is choosing
                var still = done ? swordStills.Get(piece, MyTeam(), SwordOf(e, piece)) : null;
                var face = e < State.Faces.Count ? State.Faces[e] : null;
                bool white = MyTeam() == 0;
                if (still != null) mate.Face.Set(still.Picture, !white, still.Head);
                else mate.Face.Set(face != null ? face : Icon(white ? "Pawn_White" : "Pawn_Black"), !white);
                mate.Root.style.translate = new Translate(-340f * (1f - EoBack(Ph(t, .04f + .05f * k, .3f))), 0f);
            }
        }

        // One of the five at the foot: a thick leaning plate with the piece's head and shoulders on it, gold and larger while it is marked,
        // that gives under a press. Its words are labels of the screen's.
        sealed class PickTile : VisualElement
        {
            public const float Give = 4f;
            const float Deep = 5f, DeepOn = 6f, Frame = 2f, FrameOn = 3.4f;
            static readonly Color Side = new Color32(18, 9, 4, 255), SideOn = new Color32(138, 82, 6, 255), Shadow = new Color32(8, 4, 1, 255), Glow = new Color32(255, 200, 80, 255),
                FrameTop = new Color32(146, 128, 110, 255), FrameLow = new Color32(78, 62, 50, 255), OverTop = new Color32(222, 194, 152, 255), OverLow = new Color32(142, 112, 78, 255),
                GoldTop = new Color32(255, 238, 178, 255), GoldLow = new Color32(255, 186, 52, 255),
                Top = new Color32(107, 64, 34, 255), Low = new Color32(58, 32, 16, 255), PaleTop = new Color32(214, 172, 116, 255), PaleLow = new Color32(140, 94, 52, 255),
                OnTop = new Color32(255, 217, 118, 255), OnLow = new Color32(224, 138, 38, 255), ShutTop = new Color32(53, 42, 35, 255), ShutLow = new Color32(29, 21, 16, 255),
                Foot = new Color32(18, 8, 3, 255);

            readonly PlateInk ink = new PlateInk();
            readonly List<Vector2> way = new List<Vector2>();
            public readonly PieceKind Piece;
            public Label Name, Holder, Number;
            public bool Down;
            float on, pushed;
            bool shut, over, pale;
            Texture face;
            Rect head;

            public PickTile(PieceKind piece)
            {
                Piece = piece;
                generateVisualContent += Draw;
            }

            public float On { get => on; set { if (on != value) { on = value; MarkDirtyRepaint(); } } }
            public float Pushed { get => pushed; set { value = value < .004f ? 0f : value; if (pushed != value) { pushed = value; MarkDirtyRepaint(); } } }
            public bool Shut { get => shut; set { if (shut != value) { shut = value; MarkDirtyRepaint(); } } }
            public bool Over { get => over; set { if (over != value) { over = value; MarkDirtyRepaint(); } } }

            /// <summary>The picture and the square of it its head fills; `paleGround` behind a black piece.</summary>
            public void Face(Texture picture, Rect part, bool paleGround)
            {
                if (face == picture && head == part && pale == paleGround) return;
                face = picture;
                head = part;
                pale = paleGround;
                MarkDirtyRepaint();
            }

            public override bool ContainsPoint(Vector2 p)
            {
                float w = contentRect.width, h = contentRect.height, lean = h * SlantPlate.Lean;
                if (p.y < 0f || p.y > h) return false;
                float left = lean * (1f - p.y / h);
                return p.x >= left && p.x <= left + w - lean;
            }

            void Slab(float w, float h, float y0, float y1, float inset, float down)
            {
                float lean = SlantPlate.Lean, side = inset * Mathf.Sqrt(1f + lean * lean);
                way.Clear();
                way.Add(new Vector2(lean * (h - y0) + side, y0 + down));
                way.Add(new Vector2(w - lean * y0 - side, y0 + down));
                way.Add(new Vector2(w - lean * y1 - side, y1 + down));
                way.Add(new Vector2(lean * (h - y1) + side, y1 + down));
            }

            void Draw(MeshGenerationContext context)
            {
                float w = contentRect.width, h = contentRect.height;
                if (!(w > 8f) || !(h > 8f)) return;
                float pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint), deep = Mathf.Lerp(Deep, DeepOn, on), down = pushed * Give, frame = Mathf.Lerp(Frame, FrameOn, on);
                ink.Begin(pixel);
                Slab(w, h, 0f, h, 0f, deep + 5f);
                var dark = Shadow;
                dark.a = StageKit.Darkening(.5f);
                ink.Fill(way, 0f, dark, dark, 0f, h, 12f);
                if (on > 0f)
                {
                    Slab(w, h, 0f, h, 0f, 2f);
                    var light = Glow;
                    light.a = .5f * on;
                    ink.Fill(way, -2f, light, light, 0f, h, 22f);
                }
                var side = Color.Lerp(Side, SideOn, on);
                Slab(w, h, 0f, h, 0f, deep);
                ink.Fill(way, 0f, side, side, 0f, h, pixel);
                Slab(w, h, 0f, h, 0f, down);
                bool lit = over && !shut;
                ink.Fill(way, 0f, Color.Lerp(lit ? OverTop : FrameTop, GoldTop, on), Color.Lerp(lit ? OverLow : FrameLow, GoldLow, on), 0f, h, pixel);
                Slab(w, h, frame, h - frame, frame, down);
                ink.Fill(way, 0f, shut ? ShutTop : Color.Lerp(pale ? PaleTop : Top, OnTop, on), shut ? ShutLow : Color.Lerp(pale ? PaleLow : Low, OnLow, on), 0f, h, pixel);
                ink.Send(context);
                if (face != null && head.width > 0f)
                {
                    float size = h * .98f, wide = size / head.width, tall = size / head.height, x = (w - size) * .5f, y = h * .05f + down;
                    float shade = shut ? .42f : 1f;
                    LeanPicture.Cut(context, way, face, new Rect(x - head.x * wide, y - head.y * tall, wide, tall), new Color(shade, shade, shade, 1f));
                }
                ink.Begin(pixel);
                // The shade under the name: it comes up over a short stretch and is whole behind the letters (a fill's colours run from one
                // corner of its slab to the other, so one slab reached full dark only below the name, and a pale piece showed through it).
                Color foot = Foot, clear = Foot;
                foot.a = 1f;
                clear.a = 0f;
                Slab(w, h, h * .50f, h * .74f, frame, down);
                ink.Fill(way, 0f, clear, foot, h * .50f + down, h * .74f + down, .01f);
                Slab(w, h, h * .74f, h - frame, frame, down);
                ink.Fill(way, 0f, foot, foot, 0f, h, .01f);
                if (lit && on < .5f)
                {
                    var white = Color.white;
                    white.a = .1f;
                    Slab(w, h, frame, h - frame, frame, down);
                    ink.Fill(way, 0f, white, white, 0f, h, pixel);
                }
                ink.Send(context);
            }
        }

        // ---------------------------------------------------------------- ③ our team's pieces

        sealed class TeamPanel
        {
            public VisualElement Root;
            public DuelPanel Panel;
            public Label Piece, Who;
            public Rect Place;
            public bool Me;
            public string Key = "";
        }

        // The panels: this PC's own and another's, the clear gap between two, the most a row takes, how far they lean, how fast one falls in.
        static readonly Vector2 TeamMine = new Vector2(299f, 470f), TeamOther = new Vector2(240f, 404f);
        const float TeamGap = 16f, TeamRow = 1120f, TeamLean = .162f, TeamTop = 178f, TeamMineTop = 142f, TeamFoot = 84f, TeamMineFoot = 98f, TeamFall = .24f;

        VisualElement teamGroup, teamTitle;
        Label teamSize;
        LoadLine teamLoad;
        readonly List<TeamPanel> teamCards = new List<TeamPanel>();
        int teamLaid = -1;

        void BuildTeam(VisualElement box)
        {
            teamGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            teamTitle = WoodTitle(teamGroup, Loc.T("우리 팀이 선택한 기물"));
            ModeTag(teamGroup, true, out teamSize);
            for (int i = 0; i < LoadingStudio.PerTeam; i++)
            {
                var card = new TeamPanel { Root = RBox(teamGroup, 0f, 0f, 10f, 10f), Panel = new DuelPanel(DuelPanel.Kind.Ours) { Lean = TeamLean } };
                Fill(card.Panel);
                card.Root.Add(card.Panel);
                card.Piece = Headline(RLabel(card.Root, "", 32f, PanelName, false));
                card.Who = Bold(RLabel(card.Root, "", 14f, PanelTag, false));
                card.Who.style.overflow = Overflow.Hidden;
                card.Who.style.textOverflow = TextOverflow.Ellipsis;
                teamCards.Add(card);
            }
            teamLoad = BuildLoadLine(teamGroup);
        }

        // Panel k is player k of our side: this PC's own in the middle, the others left and right of it in turn.
        void LayTeam(int n)
        {
            float mine = TeamMine.x, other = TeamOther.x, total = mine + (n - 1) * (other + TeamGap), fit = Mathf.Min(1f, (TeamRow - (n - 1) * TeamGap) / (total - (n - 1) * TeamGap));
            mine *= fit;
            other *= fit;
            total = mine + (n - 1) * (other + TeamGap);
            int middle = (n - 1) / 2;
            float x = PickMiddle - total * .5f, end = TeamMineTop + TeamMine.y;
            for (int spot = 0; spot < n; spot++)
            {
                // (spot 0 at the left; the middle one is this PC's own)
                int k = spot == middle ? 0 : spot < middle ? spot + 1 : spot;
                var card = teamCards[k];
                bool me = spot == middle;
                float wide = me ? mine : other, tall = me ? TeamMine.y : TeamOther.y, top = me ? TeamMineTop : TeamTop, foot = me ? TeamMineFoot : TeamFoot;
                card.Me = me && State.Me >= 0;
                // every side stands on one slanted line, whatever its height
                float left = x - TeamLean * (top + tall - end) - TeamLean * TeamMine.y * .5f;
                card.Place = new Rect(left, top, wide + TeamLean * tall, tall);
                RPlace(card.Root, card.Place.x, card.Place.y, card.Place.width, card.Place.height);
                card.Panel.Foot = tall - foot;
                card.Panel.Gold = card.Me ? 1f : 0f;
                card.Panel.Stage(duelWarm != null ? duelWarm : duelWarm = Resources.Load<Texture2D>("Backdrops/DuelWarm"), new Rect(-StageWide * .06f - card.Place.x, -card.Place.y + 6f, StageWide * 1.12f, StageTall * 1.12f));
                float at = tall - foot + (me ? 36f : 31f), size = me ? 42f : 32f;
                Line(card.Piece, at, size * 1.3f);
                Line(card.Who, at + (me ? 33f : 28f), 20f);
                card.Piece.style.color = card.Me ? GoldName : PanelName;
                card.Who.style.color = card.Me ? GoldTag : PanelTag;
                card.Who.style.fontSize = me ? 15f : 13f;
                card.Key = "";
                x += wide + TeamGap;

                void Line(VisualElement word, float y, float high) => RPlace(word, TeamLean * (tall - y) + 6f, y - high * .5f, wide - 12f, high);
            }
        }

        void SyncTeam(float u)
        {
            teamTitle.style.translate = new Translate(-700f * (1f - EoBack(Ph(u, 0f, TeamTitleIn))), 0f);
            Say(teamSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            int n = Mathf.Clamp(sideUs.Count, 1, teamCards.Count), laid = n * 2 + (State.Me >= 0 ? 1 : 0);
            if (laid != teamLaid)
            {
                teamLaid = laid;
                LayTeam(n);
            }
            var shake = Vector2.zero;
            for (int k = 0; k < teamCards.Count; k++)
            {
                var card = teamCards[k];
                float at = TeamCardAt + TeamCardStep * k, fall = Ph(u, at - TeamFall, TeamFall), landed = u - at;
                bool here = k < n && k < sideUs.Count && fall > 0f;
                Shown(card.Root, here);
                if (!here) continue;
                int e = sideUs[k];
                var piece = PickOf(e);
                SayFit(card.Piece, piece != PieceKind.Pawn ? Loc.T(ChessPieces.Name(piece)) : "", k == 0 ? 42f : 32f, card.Place.width - TeamLean * card.Place.height - 16f, 15f);
                Say(card.Who, e < State.Names.Count ? State.Names[e] : "");
                StandIn(card, piece, SwordOf(e, piece));
                // from above and from below in turn, along the lean, with a small bounce
                float dir = k % 2 == 0 ? -1f : 1f, off = dir * 820f * (1f - fall * fall);
                if (landed >= 0f && landed < .2f) off = -dir * 11f * Mathf.Sin(Mathf.PI * landed / .2f) * (1f - landed / .2f);
                // they fall on as the halves of the clash come
                float gone = Ph(u, TeamSeconds, .3f);
                off -= dir * 900f * gone * gone;
                card.Root.style.translate = new Translate(-TeamLean * off, off);
                card.Root.style.scale = new Scale(new Vector2(1f, fall < 1f ? 1f + .1f * Mathf.Sin(Mathf.PI * fall) : 1f));
                float sweep = Ph(landed, .05f, .45f);
                card.Panel.Glint(sweep, landed > .05f && sweep < 1f ? .5f * (1f - sweep) : 0f);
                card.Panel.Flash = landed >= 0f ? (card.Me ? .6f : .3f) * GameSettings.FlashScale * (1f - Ph(landed, 0f, .22f)) : 0f;
                shake += Shake(landed, card.Me ? 6f : 4f, .2f, k);
            }
            teamGroup.style.translate = new Translate(shake.x, shake.y);
            teamLoad.Root.style.opacity = 1f - Ph(u, TeamSeconds, .2f);
            teamLoad.Set(State.Step, State.Percent);
        }

        // The piece with its player's sword, standing in the panel's window.
        void StandIn(TeamPanel card, PieceKind piece, int skin)
        {
            var still = swordStills.Get(piece, MyTeam(), skin);
            string key = still == null ? "" : piece + " " + skin;
            if (card.Key == key) return;
            card.Key = key;
            if (still == null) { card.Panel.Piece(null, default, 0f, 0f, 0f, 0f, 0f); return; }
            float w = card.Place.width, h = card.Place.height, foot = card.Panel.Foot, y = foot - 17f, across = w - TeamLean * h;
            // the tall ones taller, yet not by as much as they are: the small ones fill their windows too
            float tall = (card.Me ? 322f : 272f) * (.52f + .48f * LobbyStage.MenuTall(piece) / LobbyStage.MenuTall(PieceKind.King));
            float side = Mathf.Min(tall / still.Tall, Mathf.Min((y - 7f) / still.Feet.y, across * 1.52f));
            tall = side * still.Tall;
            float x = (w + TeamLean * h) * .5f - TeamLean * y;
            // (with a long sword the picture's middle, not the piece's, is what stands in the middle)
            x += (still.Feet.x - .5f) * side * .6f;
            card.Panel.Piece(still.Picture, still.Place(new Vector2(x, y), tall), 0f, w, x, y, tall * .5f);
        }
    }
}

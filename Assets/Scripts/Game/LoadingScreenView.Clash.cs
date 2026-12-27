using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // ④ of Sword Fight's screens, "결투 개시": the last thing before the arena. R624's idea stands - the screen splits on a diagonal, our
    // pieces from the left and theirs, seen for the first time, from the right, and a longsword cuts the seam (R636).
    //
    // R1185 (the user's design 8, mock-up 50): our half is the warm stage of the panels before it and theirs its blue evening
    // (Backdrops/DuelWarm, DuelNight), the pieces stand on it with their players' swords (SwordStills), this PC's own in front at the seam.
    // The halves slam together, the sword comes down the seam and stays in it with the cut glowing round it, the VS lands over both, and it
    // holds while the scene loads. The halves reach past the stage on every side, so a 21:9 window is full.
    public sealed partial class LoadingScreenView
    {
        // R645: the halves meet first (ClashMeet), then the sword comes into sight and its tip crosses the middle at ClashHit (the flash, the
        // shake and the clash's sound) and stops further down (ClashStop); the VS waits until then, so nothing covers the blade.
        const float ClashMeet = .45f, ClashHit = .85f, ClashVsAt = 1.15f, ClashTitleAt = 1.6f;

        const string ClashSwordPath = "Loading/SwordPick/ClashSword";
        const float ClashReach = 1600f;
        static readonly Color ClashIvory = new Color32(255, 246, 222, 255), Flash = new Color32(255, 246, 226, 255);

        // The seam, top to bottom of the stage; it runs on past both.
        static readonly Vector2 CutTop = new Vector2(781f, 0f), CutBottom = new Vector2(499f, 720f);
        const float CutPast = 320f;
        // The sword on the stage (its picture is 2048 x 256), how far above the top its tip starts, how fast it goes, and how far down the
        // seam it stays, a share of it. R645: 7800 px/s crossed the screen in a tenth of a second and could not be seen.
        const float BladeLong = 760f, BladeTall = 95f, SwingFrom = -140f, SwingSpeed = 2600f, BladeStays = .86f;
        // how far the halves are pushed apart by it, and by how much more they drift while it holds
        const float CutPart = 4f, CutDrift = 5f;
        static readonly float[] GhostBack = { 50f, 105f, 165f }, GhostAlpha = { .34f, .18f, .08f };

        // Where the pieces of our side stand, first to last (theirs the other way round): the middle of their feet, and how large a metre is;
        // three in front, the first at the seam, and three behind between them.
        static readonly Vector3[] ClashSpots =
        {
            new Vector3(408f, 582f, 114f), new Vector3(250f, 534f, 100f), new Vector3(116f, 494f, 89f),
            new Vector3(498f, 450f, 75f), new Vector3(344f, 440f, 72f), new Vector3(200f, 430f, 70f)
        };
        static readonly Color OursLight = new Color(1f, .975f, .93f), TheirsLight = new Color(.80f, .83f, .97f);

        VisualElement clashGroup, clashNight, clashShake, clashFlash, clashSword;
        StageBack clashLeft, clashRight;
        SeamLight clashSeam;
        SwordEmbers clashEmbers;
        StageBits clashBits;
        Label clashVs;
        readonly ClashTeam[] clashTeams = new ClashTeam[2];
        LoadLine clashLoad;
        readonly List<VisualElement>[] clashFigures = { new List<VisualElement>(), new List<VisualElement>() };
        readonly List<SoftOval>[] clashShadows = { new List<SoftOval>(), new List<SoftOval>() };
        readonly List<VisualElement> clashGhosts = new List<VisualElement>();
        float clashLast = -1f, clashSparked;

        // A side's name on its plate and its players beside it.
        sealed class ClashTeam
        {
            public VisualElement Root;
            public Label Name;
            public readonly List<(VisualElement Root, HexFace Face, Label Name)> Players = new List<(VisualElement, HexFace, Label)>();
        }

        static Vector2 CutDir => (CutBottom - CutTop).normalized;
        static float CutLength => (CutBottom - CutTop).magnitude;
        // where the seam crosses height y
        static float SeamX(float y) => CutTop.x + (CutBottom.x - CutTop.x) * (y - CutTop.y) / (CutBottom.y - CutTop.y);
        // how long the sword takes from the middle of the screen to its stop, slowing evenly
        static float StabFor => 2f * (BladeStays - .5f) * CutLength / SwingSpeed;
        static float ClashStop => ClashHit + StabFor;

        // how far down the seam the sword's tip is (stage pixels from CutTop): the middle of the screen at ClashHit
        static float SwingTip(float c)
        {
            float s = Mathf.Min(c - ClashHit, StabFor);
            return CutLength * .5f + SwingSpeed * (s <= 0f ? s : s - s * s / (2f * StabFor));
        }

        // ---------------------------------------------------------------- building

        void BuildClash(VisualElement box)
        {
            clashGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            clashNight = RBox(clashGroup, -ClashReach, -ClashReach, StageWide + ClashReach * 2f, StageTall + ClashReach * 2f);
            clashNight.style.backgroundColor = new Color(16 / 255f, 9 / 255f, 5 / 255f);
            clashShake = RBox(clashGroup, 0f, 0f, StageWide, StageTall);
            const float up = -ClashReach, down = StageTall + ClashReach, left = -ClashReach, right = StageWide + ClashReach;
            clashLeft = new StageBack("DuelWarm", new Vector2(left, up), new Vector2(SeamX(up), up), new Vector2(SeamX(down), down), new Vector2(left, down));
            clashRight = new StageBack("DuelNight", new Vector2(SeamX(up), up), new Vector2(right, up), new Vector2(right, down), new Vector2(SeamX(down), down));
            clashShake.Add(clashRight);
            clashShake.Add(clashLeft);
            // (from the hindmost to the front)
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < LoadingStudio.PerTeam; i++)
                {
                    var parent = side == 0 ? clashLeft : clashRight;
                    var figure = RBox(null, 0f, 0f, 10f, 10f);
                    var shadow = new SoftOval(side == 0 ? new Color(30 / 255f, 12 / 255f, 3 / 255f, .74f) : new Color(8 / 255f, 6 / 255f, 16 / 255f, .74f));
                    parent.Insert(0, figure);
                    parent.Insert(0, shadow);
                    clashFigures[side].Add(figure);
                    clashShadows[side].Add(shadow);
                }

            clashSeam = new SeamLight(new Vector2(SeamX(-CutPast), -CutPast), new Vector2(SeamX(StageTall + CutPast), StageTall + CutPast));
            RPlace(clashSeam, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashSeam);
            // the after-images first, so the sword itself is drawn over them; each sits with its tip on CutTop, turned
            // about its tip to point down the seam, and is moved along the seam
            var blade = Resources.Load<Texture2D>(ClashSwordPath);
            if (blade == null) Debug.LogWarning("[Loading] 결투 칼 그림이 없습니다: Resources/" + ClashSwordPath);
            var along = CutDir;
            for (int k = 0; k <= GhostBack.Length; k++)
            {
                var e = RBox(clashShake, CutTop.x - BladeLong, CutTop.y - BladeTall / 2f, BladeLong, BladeTall);
                RStretch(e, blade);
                e.style.transformOrigin = new TransformOrigin(Length.Percent(100f), Length.Percent(50f), 0f);
                e.style.rotate = new Rotate(new Angle(Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg, AngleUnit.Degree));
                e.style.opacity = 0f;
                if (k < GhostBack.Length) clashGhosts.Add(e);
                else clashSword = e;
            }
            // R973 (시안 A): embers off the seam
            clashEmbers = new SwordEmbers(new Vector2(SeamX(0f), 0f), new Vector2(SeamX(StageTall), StageTall));
            RPlace(clashEmbers, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashEmbers);
            clashFlash = RBox(clashShake, left, up, right - left, down - up);
            clashFlash.style.backgroundColor = Flash;
            clashVs = PlainVs(clashShake, 254f, 196f);
            clashVs.style.color = ClashIvory;
            clashVs.style.textShadow = new TextShadow { offset = new Vector2(3f, 9f), blurRadius = 0f, color = new Color32(168, 116, 42, 255) };
            clashShake.Add(clashBits = new StageBits());

            for (int side = 0; side < 2; side++) clashTeams[side] = BuildClashTeam(clashGroup, side == 0);
            clashLoad = BuildLoadLine(clashGroup);
        }

        static ClashTeam BuildClashTeam(VisualElement parent, bool ours)
        {
            var team = new ClashTeam { Root = Box(ours ? "ld-side" : "ld-side ld-side-them") };
            var plate = Box(ours ? "ld-side-name wn" : "ld-side-name ld-side-night wn");
            plate.Add(team.Name = Headline(Text("", ours ? "ld-side-word" : "ld-side-word ld-side-word-night")));
            team.Root.Add(plate);
            var names = Box("ld-side-list");
            for (int i = 0; i < LoadingStudio.PerTeam; i++)
            {
                var one = Box("ld-who");
                var face = new HexFace();
                face.AddToClassList("ld-who-face");
                var name = Text("", "ld-who-name");
                one.Add(face);
                one.Add(name);
                names.Add(one);
                team.Players.Add((one, face, name));
            }
            team.Root.Add(names);
            parent.Add(team.Root);
            return team;
        }

        // ---------------------------------------------------------------- every frame

        void SyncClash(float c)
        {
            if (c < clashLast) { clashBits.Clear(); clashSparked = 0f; }
            float before = clashLast, dt = clashLast >= 0f ? Mathf.Clamp(c - clashLast, 0f, .05f) : 0f;
            clashLast = c;
            bool At(float when) => before < when && c >= when && c - when < .3f;
            var down = CutDir;
            var across = new Vector2(down.y, -down.x);   // from our half into theirs
            float tip = SwingTip(c), stop = ClashStop;
            // they come faster and faster, and stop dead against each other
            float come = Ph(c, .04f, ClashMeet - .04f), far = 1f - come * come;
            var part = across * (CutPart * Eo3(Ph(c, stop - .06f, .16f)) + CutDrift * Eo3(Ph(c, stop, 2.6f)));
            // (until they meet the hall and our panels, falling on, are behind them)
            Shown(clashNight, c >= ClashMeet);
            // as far out as the window is wide, whatever its shape
            float away = StageWide * Mathf.Max(1f, screen.layout.width / Mathf.Max(1f, screen.layout.height) * (StageTall / StageWide));
            clashLeft.style.translate = new Translate(-away * far - part.x, -part.y);
            clashRight.style.translate = new Translate(away * far + part.x, part.y);
            for (int side = 0; side < 2; side++) SyncClashSide(side, side == 0 ? sideUs : sideThem, c);

            clashSeam.Set(c < ClashMeet ? 0f : tip + CutPast / down.y + (c > ClashHit ? CutLength * Eo3(Ph(c, stop - .04f, .16f)) : 0f), c >= ClashMeet ? 1f - .55f * Ph(c, stop, .5f) : 0f);
            // R973: a few embers as the halves meet, all of them once the sword is in
            clashEmbers.Set(c, Ph(c, ClashMeet, .5f) * Mathf.Lerp(.5f, 1f, Ph(c, stop, .4f)));
            // R636: the project blends in linear light, where .1 already reads as a light flash
            float met = c - ClashMeet, hit = c - ClashHit, vs = c - ClashVsAt - ClashVsLand;
            float flash = (met < 0f ? 0f : .09f * (1f - Ph(met, 0f, .16f))) + (hit < 0f ? 0f : .06f * (1f - Ph(hit, 0f, .14f))) + (vs < 0f ? 0f : .05f * (1f - Ph(vs, 0f, .16f)));
            clashFlash.style.opacity = flash * GameSettings.FlashScale;
            bool shown = tip > SwingFrom, flying = shown && c < stop;
            clashSword.style.opacity = shown ? 1f : 0f;
            // (it trembles as it sticks)
            float ring = c > stop ? 1.6f * Mathf.Exp(-9f * (c - stop)) * Mathf.Sin((c - stop) * 95f) * GameSettings.ShakeScale : 0f;
            clashSword.style.translate = new Translate(down.x * tip + across.x * ring, down.y * tip + across.y * ring);
            for (int k = 0; k < clashGhosts.Count; k++)
            {
                float back = tip - GhostBack[k];
                clashGhosts[k].style.opacity = flying && back > SwingFrom ? GhostAlpha[k] : 0f;
                clashGhosts[k].style.translate = new Translate(down.x * back, down.y * back);
            }
            // sparks off the seam as the halves hit, along the blade's way, where it stops, and round the VS as it lands
            if (At(ClashMeet)) for (int k = 0; k < 7; k++) clashBits.Sparks(CutTop + down * (CutLength * (.08f + .14f * k)), 7, 560f, SparkGold);
            if (c - stop < .3f)
                for (; clashSparked < tip; clashSparked += 36f)
                    if (clashSparked > 0f) clashBits.Sparks(CutTop + down * clashSparked, 4, 480f, SparkGold);
            if (At(stop)) clashBits.Sparks(CutTop + down * tip, 34, 760f, SparkGold);
            if (At(ClashVsAt + ClashVsLand))
            {
                clashBits.Sparks(new Vector2(PickMiddle, 372f), 30, 860f, SparkGold);
                clashBits.Ring(new Vector2(PickMiddle, 372f), 480f, .48f, new Color32(255, 226, 150, 255), .8f, 13f);
            }
            clashBits.Step(dt);
            SyncVs(clashVs, c, ClashVsAt + ClashVsLand, 1.6f);
            var shake = Shake(met, 10f, .24f, 5) + Shake(hit, 14f, .3f, 3) + Shake(vs, 9f, .26f, 8);
            clashShake.style.translate = new Translate(shake.x, shake.y);

            for (int side = 0; side < 2; side++)
            {
                var team = clashTeams[side];
                var list = side == 0 ? sideUs : sideThem;
                float k = Ph(c, ClashTitleAt - .1f, .26f);
                team.Root.style.translate = new Translate((side == 0 ? -1f : 1f) * 520f * (1f - EoBack(k)), 0f);
                team.Root.style.visibility = k > 0f ? Visibility.Visible : Visibility.Hidden;
                Say(team.Name, State.Me < 0 ? side == 0 ? Loc.T("백팀") : Loc.T("흑팀") : side == 0 ? Loc.T("우리 팀") : Loc.T("상대 팀"));
                bool white = (side == 0 ? MyTeam() : 1 - MyTeam()) == 0;
                for (int i = 0; i < team.Players.Count; i++)
                {
                    var one = team.Players[i];
                    Shown(one.Root, i < list.Count);
                    if (i >= list.Count) continue;
                    int e = list[i];
                    Say(one.Name, e < State.Names.Count ? State.Names[e] : "");
                    one.Name.EnableInClassList("ld-who-me", e == State.Me);
                    var piece = PickOf(e);
                    var still = swordStills.Get(piece, white ? 0 : 1, SwordOf(e, piece));
                    if (still != null) one.Face.Set(still.Picture, !white, still.Head);
                    else one.Face.Set(Icon((piece == PieceKind.Pawn ? "Pawn" : piece.ToString()) + (white ? "_White" : "_Black")), !white);
                }
            }
            clashLoad.Root.style.opacity = Ph(c, ClashTitleAt, .25f);
            clashLoad.Set(State.Step, State.Percent);
        }

        void SyncClashSide(int side, List<int> list, float c)
        {
            int n = Mathf.Min(list.Count, LoadingStudio.PerTeam), team = side == 0 ? MyTeam() : 1 - MyTeam();
            for (int k = 0; k < clashFigures[side].Count; k++)
            {
                var figure = clashFigures[side][k];
                var shadow = clashShadows[side][k];
                Shown(figure, k < n);
                Shown(shadow, k < n);
                if (k >= n) continue;
                var piece = PickOf(list[k]);
                var spot = ClashSpots[Mathf.Min(k, ClashSpots.Length - 1)];
                // two stand a little nearer to the middle of their half than three
                if (n == 1) spot.x -= 40f; else if (n == 2) spot.x -= 24f;
                var feet = new Vector2(side == 0 ? spot.x : StageWide - spot.x, spot.y);
                float tall = LobbyStage.MenuTall(piece == PieceKind.Pawn ? PieceKind.Rook : piece) * PickStage.Size(piece) * spot.z;
                var still = swordStills.Get(piece, team, SwordOf(list[k], piece));
                string key = figure.userData as string ?? "";
                if (still != null)
                {
                    // (theirs is ours turned over)
                    var at = still.Place(feet, tall, side == 1);
                    RPlace(figure, at.x, at.y, at.width, at.height);
                    figure.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(still.Feet.y * 100f), 0f);
                    // R1185: they breathe, each in its own time
                    figure.style.scale = new Scale(new Vector2(side == 0 ? 1f : -1f, 1f + .008f * Mathf.Sin(c * 2.8f + k * 1.7f + side * .9f)));
                    if (key != "3d")
                    {
                        key = "3d";
                        figure.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
                    }
                    if (figure.style.backgroundImage.value.renderTexture != still.Picture) figure.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(still.Picture));
                }
                else
                {
                    // its chess icon, until its sword has come in (a piece nobody chose has none)
                    if (key == "3d") key = "";
                    RPlace(figure, feet.x - tall * .5f, feet.y - tall, tall, tall);
                    figure.style.scale = new Scale(Vector2.one);
                    SetFigure(figure, ref key, piece, team);
                }
                RPlace(shadow, feet.x - tall * .34f, feet.y - tall * .055f, tall * .68f, tall * .11f);
                float light = 1f - .05f * k;
                var tint = side == 0 ? OursLight : TheirsLight;
                figure.style.unityBackgroundImageTintColor = new Color(tint.r * light, tint.g * light, tint.b * light, 1f);
                figure.userData = key;
            }
        }

        // ---------------------------------------------------------------- what it is drawn with

        // The cut, glowing gold from its start down to `reach` along the seam, whiter at its end by `heat`.
        sealed class SeamLight : VisualElement
        {
            static readonly Color Wide = new Color32(255, 170, 40, 255), Near = new Color32(255, 206, 84, 255), Core = new Color32(255, 248, 224, 255);
            readonly PlateInk ink = new PlateInk();
            readonly List<Vector2> way = new List<Vector2>();
            readonly Vector2 from, along, across;
            readonly float length;
            float reach = -1f, heat = -1f;

            public SeamLight(Vector2 from, Vector2 to)
            {
                this.from = from;
                length = (to - from).magnitude;
                along = (to - from) / length;
                across = new Vector2(along.y, -along.x);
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
                if (reach <= 0f || heat <= 0f) return;
                ink.Begin(1f / Mathf.Max(.5f, scaledPixelsPerPoint));
                Line(4f, 34f, 62f, Wide, .24f + .34f * heat);
                Line(4f, 15f, 26f, Near, .62f + .34f * heat);
                Line(4.5f, 0f, 1.4f, Core, 1f);
                var end = Near;
                end.a = .8f * heat;
                if (reach < length) ink.Blot(from + along * reach, 70f, 70f, end, 24);
                ink.Send(context);
            }

            void Line(float wide, float past, float soft, Color colour, float alpha)
            {
                Vector2 p = from, q = from + along * reach, half = across * (wide * .5f);
                way.Clear();
                way.Add(p - half);
                way.Add(p + half);
                way.Add(q + half);
                way.Add(q - half);
                colour.a = alpha;
                ink.Fill(way, -past, colour, colour, 0f, 1f, soft);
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

        // R973 (사용자 "A랑 D 섞어줘", 시안 A "이음선 불씨"): once the halves have met, embers rise off the seam - small gold
        // to orange motes that drift up with a little sway, flicker and burn out, each one coming back at a fresh point
        // of the seam when it does (the soft gold glow along the seam went in R1148). Worked out from
        // the clash's time alone (every PC the same), drawn feathered (RSlant.Feathered).
        sealed class SwordEmbers : VisualElement
        {
            const int Count = 70;
            static readonly Color Hot = MenuArt.Hex(0xffd88a), Warm = MenuArt.Hex(0xff9a3c);
            static readonly List<Vector2> Quad = new List<Vector2>(4);

            readonly Vector2 top, bottom;
            float time = -1f, amount;

            public SwordEmbers(Vector2 top, Vector2 bottom)
            {
                this.top = top;
                this.bottom = bottom;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            // `amount`: how many of them are alight (0..1).
            public void Set(float now, float amountNow)
            {
                if (amountNow <= 0f && amount <= 0f) return;
                time = now;
                amount = amountNow;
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

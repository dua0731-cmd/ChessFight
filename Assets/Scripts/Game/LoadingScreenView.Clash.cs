using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // ④ of Sword Fight's screens, "결투 개시": the last thing before the arena. R624's idea stands - the screen splits on a
    // diagonal, our pieces from the left and theirs, seen for the first time, from the right; R636's longsword cuts the
    // seam where they meet, with its sparks, the embers (R973) and the shake; a VS lands, and it holds while the scene loads.
    //
    // R1148 (2026-12-23, the user on the mock-ups: "7-A", 갈라지는 홀): both halves are the hall the other screens stand in,
    // over the arena's board - ours lit, theirs in the dark - in place of the blue and the red one, the pieces stand in one
    // row on it, each side's first in front at the seam, and the words are the hall's: the title and the sides' names at the
    // top, the loading line at the foot. The halves reach past the stage on every side, so a 21:9 window is full (R624's
    // stopped at the stage and left black at both its ends).
    public sealed partial class LoadingScreenView
    {
        // R645: the halves meet first (ClashMeet), then the sword comes into sight and its tip crosses the middle at ClashHit
        // (the flash, the shake and the clash's sound); the VS waits until the cut is open, so nothing covers the blade.
        const float ClashMeet = .45f, ClashHit = .85f, ClashVsAt = 1.15f, ClashTitleAt = 1.6f;

        const string ClashSwordPath = "Loading/SwordPick/ClashSword";
        // One picture a half, hall and board together (ArtSource/Loading/SwordPick/Clash/clash_halls.py), and the part of
        // the stage's plane it covers.
        const string ClashHallPath = "Loading/SwordPick/ClashHall";
        static readonly Rect ClashPicture = new Rect(-640f, -120f, 2560f, 960f);
        const float ClashReach = 1600f;
        static readonly Color ClashDark = new Color32(20, 12, 8, 255), Gold = new Color32(245, 209, 128, 255), Flash = new Color32(255, 246, 226, 255);

        // The seam, top to bottom of the stage; it runs on past both.
        static readonly Vector2 CutTop = new Vector2(781f, 0f), CutBottom = new Vector2(499f, 720f);
        const float CutPast = 320f;
        // The sword on the stage (its picture is 2048 x 256), how far above the top its tip starts, how fast it goes, and how
        // far it leans off the seam about its tip (degrees), so the cut glowing behind the tip shows beside the blade.
        // R645: 7800 px/s crossed the screen in a tenth of a second and could not be seen; 2600 takes about .3 s.
        const float BladeLong = 720f, BladeTall = 90f, SwingFrom = -140f, SwingSpeed = 2600f, BladeTilt = 6f;
        // The cut's line and the dark one under it, its white-hot stretch behind the tip, how far the halves slip and part.
        const float CutWide = 5f, CutShade = 14f, CutHot = 130f, CutSlip = 9f, CutPart = 3f;
        static readonly float[] GhostBack = { 50f, 105f, 165f }, GhostAlpha = { .34f, .18f, .08f };
        const int SparkCount = 12;

        // Where the pieces of a side stand, first to last: the first at the seam, in front and tallest, each further one
        // out toward the screen's side, a little back (higher) and smaller. Feet (y) and heights of the most there can be.
        static readonly float[] ClashFeet = { 646f, 622f, 602f, 588f, 577f, 568f }, ClashTall = { 412f, 340f, 326f, 306f, 290f, 276f };
        static readonly float[] ClashFirst = { 430f, 853f }, ClashLast = { 78f, 1202f };
        const float ClashStep = 126f;

        VisualElement clashGroup, clashShake, clashFlash, clashSword, clashWords;
        ClashHalf clashLeft, clashRight;
        ClashSeam clashSeam;
        SwordEmbers clashEmbers;
        Label clashVs, clashSize;
        Label[] clashHeads;
        LoadLine clashLoad;
        readonly List<VisualElement>[] clashFigures = { new List<VisualElement>(), new List<VisualElement>() };
        readonly List<SoftOval>[] clashShadows = { new List<SoftOval>(), new List<SoftOval>() };
        // R977: the pieces are the match's own 3D models (SwordClashFigures)
        readonly SwordClashFigures clashModels = new SwordClashFigures();
        readonly List<VisualElement> clashGhosts = new List<VisualElement>(), clashSparks = new List<VisualElement>();

        static Vector2 CutDir => (CutBottom - CutTop).normalized;
        static float CutLength => (CutBottom - CutTop).magnitude;
        // where the seam crosses height y
        static float SeamX(float y) => CutTop.x + (CutBottom.x - CutTop.x) * (y - CutTop.y) / (CutBottom.y - CutTop.y);
        // how far down the seam the sword's tip is (stage pixels from CutTop): the middle of the screen at ClashHit
        static float SwingTip(float c) => CutLength * .5f + SwingSpeed * (c - ClashHit);
        static float SparkLong(int k) => 12f + 3f * (k % 4);

        // ---------------------------------------------------------------- building

        void BuildClash(VisualElement box)
        {
            clashGroup = RBox(box, 0f, 0f, StageWide, StageTall);
            clashShake = RBox(clashGroup, 0f, 0f, StageWide, StageTall);
            const float up = -ClashReach, down = StageTall + ClashReach, left = -ClashReach, right = StageWide + ClashReach;
            clashLeft = new ClashHalf(Resources.Load<Texture2D>(ClashHallPath + "Us"), new Vector2(left, up), new Vector2(SeamX(up), up), new Vector2(SeamX(down), down), new Vector2(left, down));
            clashRight = new ClashHalf(Resources.Load<Texture2D>(ClashHallPath + "Them"), new Vector2(SeamX(up), up), new Vector2(right, up), new Vector2(right, down), new Vector2(SeamX(down), down));
            foreach (var half in new[] { clashLeft, clashRight })
            {
                RPlace(half, 0f, 0f, StageWide, StageTall);
                clashShake.Add(half);
            }
            // (from the hindmost to the front)
            for (int side = 0; side < 2; side++)
                for (int i = 0; i < LoadingStudio.PerTeam; i++)
                {
                    var parent = side == 0 ? clashLeft : clashRight;
                    var figure = RBox(null, 0f, 0f, 10f, 10f);
                    figure.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Bottom);
                    var shadow = new SoftOval(new Color(8 / 255f, 4 / 255f, 2 / 255f, .72f));
                    parent.Insert(0, figure);
                    parent.Insert(0, shadow);
                    clashFigures[side].Add(figure);
                    clashShadows[side].Add(shadow);
                }

            clashSeam = new ClashSeam(new Vector2(SeamX(-CutPast), -CutPast), new Vector2(SeamX(StageTall + CutPast), StageTall + CutPast));
            RPlace(clashSeam, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashSeam);
            // R973 (시안 A): embers off the seam, over the halves and the cut
            clashEmbers = new SwordEmbers(new Vector2(SeamX(0f), 0f), new Vector2(SeamX(StageTall), StageTall));
            RPlace(clashEmbers, 0f, 0f, StageWide, StageTall);
            clashShake.Add(clashEmbers);
            clashFlash = RBox(clashShake, left, up, right - left, down - up);
            clashFlash.style.backgroundColor = Flash;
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
                e.style.rotate = new Rotate(new Angle(Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg + BladeTilt, AngleUnit.Degree));
                e.style.opacity = 0f;
                if (k < GhostBack.Length) clashGhosts.Add(e);
                else clashSword = e;
            }
            for (int k = 0; k < SparkCount; k++)
            {
                var spark = RBox(clashShake, 0f, 0f, SparkLong(k), 3f);
                spark.style.backgroundColor = k % 3 == 0 ? Flash : Gold;
                Round(spark, 1.5f);
                spark.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(50f), 0f);
                spark.style.opacity = 0f;
                clashSparks.Add(spark);
            }
            clashVs = PlainVs(clashShake, 280f, 136f);

            clashWords = RBox(clashGroup, 0f, 0f, StageWide, StageTall);
            HallHead(clashWords, 40f, 24f, Loc.T("소드 파이트"), Loc.T("결투 개시"), 36f, out clashSize);
            clashHeads = BuildTeamHeads(clashWords);
            RPlace(clashHeads[0], 40f, 108f, 300f, 28f);
            RPlace(clashHeads[1], StageWide - 344f, 108f, 300f, 28f);
            clashLoad = BuildLoadLine(clashWords);
            clashLoad.Step.style.color = HallWhite;   // over the lit board
        }

        // Where the k-th of a side `n` strong stands: the middle of its feet (x, y) and its height (z).
        static Vector3 ClashPlace(int side, int k, int n)
        {
            float step = n > 1 ? Mathf.Min(ClashStep, Mathf.Abs(ClashLast[side] - ClashFirst[side]) / (n - 1)) : 0f;
            return new Vector3(ClashFirst[side] + (side == 0 ? -1f : 1f) * step * k, ClashFeet[k], ClashTall[k]);
        }

        // ---------------------------------------------------------------- every frame

        void SyncClash(float c)
        {
            var down = CutDir;
            var across = new Vector2(down.y, -down.x);   // from our half into theirs
            float tip = SwingTip(c), cutEnd = ClashHit + CutLength * .5f / SwingSpeed;
            float meet = EoBack(Ph(c, 0f, ClashMeet));
            float slip = Eo3(Ph(c, cutEnd, .3f));
            var part = down * (CutSlip * slip) - across * (CutPart * slip);
            // as far out as the window is wide, whatever its shape
            float away = StageWide * Mathf.Max(1f, screen.layout.width / Mathf.Max(1f, screen.layout.height) * (StageTall / StageWide));
            clashLeft.style.translate = new Translate(-away * (1f - meet) + part.x, part.y);
            clashRight.style.translate = new Translate(away * (1f - meet) - part.x, -part.y);
            for (int side = 0; side < 2; side++) SyncClashSide(side, side == 0 ? sideUs : sideThem);

            float hit = c - ClashHit, cooled = c - cutEnd;
            // the cut, measured from its own start above the stage
            clashSeam.Set(tip + CutPast / down.y, 1f - Ph(cooled, 0f, .35f));
            // R973: a few embers as the halves meet, all of them once the sword has cut (the seam's glow went in R1148)
            clashEmbers.Set(c, Ph(c, ClashMeet, .5f) * Mathf.Lerp(.5f, 1f, Ph(cooled, 0f, .4f)));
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
            SyncVs(clashVs, c, ClashVsAt + ClashVsLand, 1.4f);
            var shake = Shake(hit, 14f, .25f, 3);
            clashShake.style.translate = new Translate(shake.x, shake.y);

            clashWords.style.opacity = Ph(c, ClashTitleAt, .25f);
            Say(clashSize, Loc.F("{0} 대 {1}", Mathf.Max(1, sideUs.Count), Mathf.Max(1, sideThem.Count)));
            SayTeamHeads(clashHeads);
            clashLoad.Set(State.Step, State.Percent);
        }

        void SyncClashSide(int side, List<int> list)
        {
            int n = Mathf.Min(list.Count, LoadingStudio.PerTeam), team = side == 0 ? MyTeam() : 1 - MyTeam();
            for (int k = 0; k < clashFigures[side].Count; k++)
            {
                var figure = clashFigures[side][k];
                var shadow = clashShadows[side][k];
                Shown(figure, k < n);
                Shown(shadow, k < n);
                if (k >= n) continue;
                var at = ClashPlace(side, k, n);
                RPlace(figure, at.x - at.z / 2f, at.y - at.z * .985f, at.z, at.z);
                RPlace(shadow, at.x - at.z * .29f, at.y - at.z * .055f, at.z * .58f, at.z * .095f);
                float light = 1f - .045f * k;
                figure.style.unityBackgroundImageTintColor = new Color(light, light, light, 1f);
                var piece = PickOf(list[k]);
                string key = figure.userData as string ?? "";
                // the match's own 3D model, else its chess icon
                var model = clashModels.Get(piece, team, side == 0);
                if (model != null)
                {
                    string want = "3d " + piece + team + side;
                    if (key != want)
                    {
                        key = want;
                        figure.style.backgroundImage = new StyleBackground(Background.FromRenderTexture((RenderTexture)model));
                        figure.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                    }
                }
                else
                {
                    if (key.StartsWith("3d ")) key = "";
                    SetFigure(figure, ref key, piece, team);
                }
                figure.userData = key;
            }
        }

        // ---------------------------------------------------------------- what it is drawn with

        // One half: its four corners filled with the part of its picture (ClashPicture) that lies there.
        sealed class ClashHalf : VisualElement
        {
            readonly List<Vector2> corners;
            readonly Texture picture;

            public ClashHalf(Texture picture, params Vector2[] corners)
            {
                this.picture = picture;
                this.corners = new List<Vector2>(corners);
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                float pixel = RSlant.PixelOf(this, StageWide);
                RSlant.Feathered(context, corners, ClashDark, null, StageWide, StageTall, null, pixel);
                if (picture == null) return;
                // the picture's own box, cut to the half: past it there is only the dark
                Shape.Clear();
                float top = ClashPicture.yMin, foot = ClashPicture.yMax;
                bool ours = corners[0].x < SeamX(corners[0].y) - 1f;
                Shape.Add(new Vector2(ours ? ClashPicture.xMin : SeamX(top), top));
                Shape.Add(new Vector2(ours ? SeamX(top) : ClashPicture.xMax, top));
                Shape.Add(new Vector2(ours ? SeamX(foot) : ClashPicture.xMax, foot));
                Shape.Add(new Vector2(ours ? ClashPicture.xMin : SeamX(foot), foot));
                // the stage's box as a part of the picture (v up)
                var part = new Rect(-ClashPicture.x / ClashPicture.width, (foot - StageTall) / ClashPicture.height, StageWide / ClashPicture.width, StageTall / ClashPicture.height);
                RSlant.Feathered(context, Shape, Color.white, picture, StageWide, StageTall, part, pixel);
            }

            static readonly List<Vector2> Shape = new List<Vector2>(4);
        }

        // The cut, drawn from its start down to `reach` along the seam: a cream line over a wider dark one, warming to
        // white-hot over its last CutHot pixels by `heat`. Repainted only when either changes.
        sealed class ClashSeam : VisualElement
        {
            readonly Vector2 from, along;
            readonly float length;
            float reach = -1f, heat = -1f;

            public ClashSeam(Vector2 from, Vector2 to)
            {
                this.from = from;
                length = (to - from).magnitude;
                along = (to - from) / length;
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
                float pixel = RSlant.PixelOf(this, StageWide), hot = Mathf.Max(0f, reach - CutHot);
                Line(context, 0f, reach, CutShade, new Color(ClashDark.r, ClashDark.g, ClashDark.b, .6f), null, pixel);
                if (hot > 0f) Line(context, 0f, hot, CutWide, HallCream, null, pixel);
                Line(context, hot, reach, CutWide, HallCream, Color.Lerp(HallCream, Color.white, heat), pixel);
            }

            static readonly List<Vector2> Quad = new List<Vector2>(4);

            void Line(MeshGenerationContext context, float a, float b, float wide, Color color, Color? end, float pixel)
            {
                Vector2 p = from + along * a, q = from + along * b, half = new Vector2(wide / 2f, 0f);
                Quad.Clear();
                Quad.Add(p - half);
                Quad.Add(p + half);
                Quad.Add(q + half);
                Quad.Add(q - half);
                RSlant.Feathered(context, Quad, color, null, StageWide, StageTall, null, pixel, end, p.y, q.y);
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

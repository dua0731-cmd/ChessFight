using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1262 왕관 길 (Core/CrownRoad) as the screens show it, leaning as every plate does (R1185): a small row of cells beside the crowns
    // in the top bar, and on the result the file itself with the pawn hopping along it.

    /// <summary>The top bar's: a cell for each square to the crown, gold as far as the pawn has come.</summary>
    public sealed class CrownRoadBar : VisualElement
    {
        const float Rim = 2.2f, Gap = 1.8f;
        static readonly Color32 Ebony = new Color32(26, 13, 6, 200), GoldTop = new Color32(255, 228, 138, 255), GoldLow = new Color32(242, 170, 46, 255),
            WoodTop = new Color32(116, 69, 31, 235), WoodLow = new Color32(82, 47, 21, 235);
        readonly PlateInk ink = new PlateInk();
        int lit;

        public CrownRoadBar()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public void Set(int squares)
        {
            if (lit == squares) return;
            lit = squares;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height, pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
            if (!(w > 8f) || !(h > 4f)) return;
            const int Cells = CrownRules.Steps;
            ink.Begin(pixel);
            ink.Fill(CrownRoadRow.Leaning(0f, w, 0f, h, h * .5f), 0f, Ebony, Ebony, 0f, 1f, pixel);
            float wide = (w - Rim * 2f - Gap * (Cells - 1)) / Cells;
            for (int i = 0; i < Cells; i++)
            {
                float x = Rim + i * (wide + Gap);
                bool on = i < lit;
                ink.Fill(CrownRoadRow.Leaning(x, x + wide, Rim, h - Rim, h * .5f), 0f, on ? GoldTop : WoodTop, on ? GoldLow : WoodLow, Rim, h - Rim, pixel);
            }
            ink.Send(context);
        }
    }

    /// <summary>The result's: the eight squares, the crown over the last, and the pawn walking what the match gave it (CrownWalk). At
    /// the end the crown is put on its head; with squares left over the next pawn sets out from the second. Step(t) poses it, so a
    /// moment held or drawn again is always the same.</summary>
    public sealed class CrownRoadRow : VisualElement
    {
        // Seconds. A hop, from one to the next; how long the crowned pawn stands before the next one comes, and its coming.
        const float HopTime = .26f, HopEvery = .34f, CrownTime = .4f, CrownStay = 1.5f, Swap = .3f;
        const float HopTall = 9f, RowTall = 21f, RowFoot = 12f, Rim = 2.4f, PawnTall = 52f;
        // Where the figure stands in its picture (256 pixels square): the soles and the top of its head.
        const float Soles = .945f, Head = .09f;

        static readonly Color32 Shade = new Color32(8, 4, 1, 140), Ebony = new Color32(26, 13, 6, 255), Line = new Color32(255, 201, 61, 255),
            IvoryTop = new Color32(255, 243, 214, 255), IvoryLow = new Color32(230, 200, 150, 255), WoodTop = new Color32(122, 74, 38, 255), WoodLow = new Color32(88, 50, 24, 255),
            LightTop = new Color32(255, 236, 158, 255), LightLow = new Color32(246, 190, 74, 255), DeepTop = new Color32(226, 158, 52, 255), DeepLow = new Color32(180, 112, 24, 255);

        struct Hop { public float At; public int From; }

        readonly PlateInk ink = new PlateInk();
        readonly List<Hop> hops = new List<Hop>();
        readonly VisualElement pawn;
        readonly MenuMarks.CrownMark goal, worn;
        int start, stood, reached, lives;
        float glow;

        /// <summary>When the (first) crown is put on, from the walk's start; below 0 when this walk reaches none.</summary>
        public float CrownAt { get; private set; }

        public CrownRoadRow()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            Add(goal = Crown(20f, 15f));
            pawn = new VisualElement { pickingMode = PickingMode.Ignore };
            pawn.style.position = Position.Absolute;
            pawn.style.width = pawn.style.height = PawnTall;
            pawn.style.left = pawn.style.top = 0f;
            pawn.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(Soles * 100f));
            GoodsPictures.PutPiece(pawn, PieceKind.Pawn, 0);
            Add(pawn);
            pawn.Add(worn = Crown(21f, 16f));
            worn.style.left = PawnTall * .5f - 10.5f;
            RegisterCallback<GeometryChangedEvent>(_ => Pose());
        }

        static MenuMarks.CrownMark Crown(float w, float h)
        {
            var crown = new MenuMarks.CrownMark(Line, new Color32(90, 58, 6, 255), 1f);
            crown.style.position = Position.Absolute;
            crown.style.flexGrow = 0f;
            crown.style.width = w;
            crown.style.height = h;
            crown.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(90f));
            return crown;
        }

        /// <summary>A leaning box, `x0` and `x1` its sides at the height `mid`.</summary>
        internal static List<Vector2> Leaning(float x0, float x1, float y0, float y1, float mid)
        {
            const float Lean = SlantPlate.Lean;
            way.Clear();
            way.Add(new Vector2(x0 + Lean * (mid - y0), y0));
            way.Add(new Vector2(x1 + Lean * (mid - y0), y0));
            way.Add(new Vector2(x1 + Lean * (mid - y1), y1));
            way.Add(new Vector2(x0 + Lean * (mid - y1), y1));
            return way;
        }

        static readonly List<Vector2> way = new List<Vector2>();

        /// <summary>The walk to show.</summary>
        public void Set(CrownWalk walk)
        {
            hops.Clear();
            start = walk.From - CrownRules.FirstSquare;
            CrownAt = -1f;
            float at = 0f;
            int from = start;
            for (int i = 0; i < walk.Steps; i++)
            {
                if (from == CrownRules.Steps)
                {
                    from = 0;
                    at += CrownStay;
                }
                hops.Add(new Hop { At = at, From = from });
                at += HopEvery;
                if (++from == CrownRules.Steps && CrownAt < 0f) CrownAt = at - HopEvery + HopTime;
            }
            Step(-1f);
        }

        float now = -1f;

        /// <summary>The walk `t` seconds after its start.</summary>
        public void Step(float t)
        {
            now = t;
            Pose();
        }

        void Pose()
        {
            float w = contentRect.width;
            if (!(w > 1f)) return;
            // the hop under way, or the last one over
            int last = -1;
            while (last + 1 < hops.Count && now >= hops[last + 1].At) last++;
            float k = last < 0 ? 1f : Mathf.Clamp01((now - hops[last].At) / HopTime);
            int from = last < 0 ? start : hops[last].From, to = last < 0 ? start : from + 1;
            bool done = last >= 0 && k >= 1f && to == CrownRules.Steps;
            float since = done ? now - hops[last].At - HopTime : 0f;
            // squares gone gold by this pawn: from where it stood before the match, or the second square for the one after a crown
            int life = 0, first = start;
            for (int i = 1; i <= last; i++) if (hops[i].From == 0) { life++; first = 0; }
            // the next pawn comes in while the crowned one goes
            float gone = 0f, come = 1f;
            if (done && last + 1 < hops.Count)
            {
                float left = hops[last + 1].At - now;
                gone = Mathf.Clamp01((Swap * 2f - left) / Swap);
                if (left < Swap)
                {
                    come = 1f - left / Swap;
                    gone = 0f;
                    done = false;
                    from = to = first = 0;
                    k = 1f;
                    life++;
                }
            }
            float over = Mathf.Lerp(X(from), X(to), k * k * (3f - 2f * k)), up = 4f * k * (1f - k) * HopTall + (1f - come) * 16f;
            float feet = contentRect.height - RowFoot - RowTall * .34f;
            pawn.style.translate = new Translate(over - PawnTall * .5f, feet - PawnTall * Soles - up - gone * 10f);
            pawn.style.opacity = come * (1f - gone);
            // it lands softly: a little lower and wider for a moment
            float landed = last >= 0 && k >= 1f ? Mathf.Clamp01((now - hops[last].At - HopTime) / .14f) : 1f, press = landed < 1f ? Mathf.Sin(landed * Mathf.PI) * .07f : 0f;
            float stretch = k < 1f ? Mathf.Sin(k * Mathf.PI) * .05f : 0f;
            pawn.style.scale = new Scale(new Vector2(1f + press - stretch, 1f - press + stretch));

            // the crown comes down onto its head, with a small wobble
            float put = done ? Mathf.Clamp01(since / CrownTime) : 0f, drop = 1f - (1f - put) * (1f - put);
            worn.style.opacity = done ? Mathf.Clamp01(put * 4f) : 0f;
            worn.style.top = PawnTall * Head - 12.5f - (1f - drop) * 16f;
            worn.style.rotate = new Rotate(done ? 9f * Mathf.Sin(put * Mathf.PI * 3f) * (1f - put) : 0f);
            goal.style.opacity = done ? 0f : 1f;
            goal.style.translate = new Translate(X(CrownRules.Steps) - 10f + 1.5f, contentRect.height - RowFoot - RowTall - 21f);

            float light = done ? Mathf.Clamp01(since / .16f) * Mathf.Lerp(1f, .55f, Mathf.Clamp01((since - .16f) / .7f)) * (1f - gone) : 0f;
            int gold = last < 0 ? start : k >= 1f ? to : from;
            if (gold == reached && first == stood && life == lives && Mathf.Abs(light - glow) < .01f) return;
            reached = gold;
            stood = first;
            lives = life;
            glow = light;
            MarkDirtyRepaint();
        }

        // The middle of the square that many squares from the second.
        float X(int steps) => Rim + (contentRect.width - Rim * 2f) * (CrownRules.FirstSquare + steps - .5f) / CrownRules.LastSquare;

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height, pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
            if (!(w > 20f) || !(h > 30f)) return;
            float top = h - RowFoot - RowTall, low = h - RowFoot, mid = (top + low) * .5f, wide = (w - Rim * 2f) / CrownRules.LastSquare;
            ink.Begin(pixel);
            if (glow > 0f)
            {
                // three spots, one in the other: one alone shows where it ends on a dark floor
                var at = new Vector2(X(CrownRules.Steps), mid - 18f);
                ink.Blot(at, 104f, 64f, new Color(1f, .74f, .3f, .13f * glow), 40);
                ink.Blot(at, 66f, 44f, new Color(1f, .8f, .34f, .2f * glow), 36);
                ink.Blot(at, 36f, 32f, new Color(1f, .88f, .5f, .3f * glow), 28);
            }
            ink.Fill(Leaning(3f, w - 3f, top + 3f, low + 7f, mid + 3f), 0f, Shade, Shade, 0f, 1f, 9f);
            ink.Fill(Leaning(0f, w, top - Rim, low + Rim + 1.6f, mid), 0f, Ebony, Ebony, 0f, 1f, pixel);
            for (int i = 0; i < CrownRules.LastSquare; i++)
            {
                // a file's first square is a dark one
                bool light = i % 2 == 1;
                int at = i - CrownRules.FirstSquare + 1;
                Color high = light ? IvoryTop : WoodTop, foot = light ? IvoryLow : WoodLow;
                float gold = at == CrownRules.Steps ? 1f : at > stood && at <= reached ? 1f : at >= 0 && at <= reached ? .38f : 0f;
                high = Color.Lerp(high, light || at == CrownRules.Steps ? LightTop : DeepTop, gold);
                foot = Color.Lerp(foot, light || at == CrownRules.Steps ? LightLow : DeepLow, gold);
                float x = Rim + i * wide;
                ink.Fill(Leaning(x + .5f, x + wide - .5f, top, low, mid), 0f, high, foot, top, low, pixel);
            }
            ink.Across(0f, w, low + Rim, low + Rim + 1.8f, mid, SlantPlate.Lean, pixel, (0f, Line), (1f, Line));
            ink.Send(context);
        }
    }
}

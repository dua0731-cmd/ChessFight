using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185 (the user 2026-12-28, mock-up 49): one leaning panel of the loading screens - a window onto a lit stage with a player's piece in
    // it (or a mini-game's picture) over a dark foot the words stand on. Ours look out on a warm stage and theirs on a blue evening
    // (Backdrops/DuelWarm, DuelNight); this PC's own, and a mini-game once it is picked, turn to gold: a thick frame that glows and a gold
    // foot. The VS between the sides is one too, all of gold. The words over it are labels of the screen's.
    public sealed class DuelPanel : VisualElement
    {
        public enum Kind { Ours, Theirs, Versus }

        const float FrameGold = 5f, FootLine = 4f, GlintWide = 46f;
        static readonly Color Ink = new Color32(14, 6, 1, 255), Behind = new Color32(18, 11, 7, 255),
            FootTop = new Color32(34, 22, 14, 255), FootLow = new Color32(15, 9, 5, 255), GoldFootTop = new Color32(255, 226, 138, 255), GoldFootLow = new Color32(243, 176, 56, 255),
            GoldTop = new Color32(255, 236, 168, 255), GoldLow = new Color32(222, 158, 56, 255), Glow = new Color32(255, 196, 84, 255),
            OursLine = new Color32(255, 248, 230, 255), TheirsLine = new Color32(214, 170, 96, 255), GoldLine = new Color32(255, 244, 206, 255),
            OursRim = new Color32(255, 240, 210, 255), TheirsRim = new Color32(196, 194, 226, 255);
        // the VS panel's metal, from its top to its foot
        static readonly Color[] Metal = { new Color32(247, 222, 156, 255), new Color32(214, 160, 76, 255), new Color32(255, 240, 190, 255), new Color32(222, 170, 86, 255), new Color32(250, 226, 160, 255) };
        static readonly float[] MetalAt = { 0f, .3f, .56f, .82f, 1f };

        readonly PlateInk ink = new PlateInk();
        readonly List<Vector2> way = new List<Vector2>(), cut = new List<Vector2>();
        readonly Kind kind;
        float lean = .14f, foot, gold, bright = 1f, flash, glint = -1f, glintAlpha, edge;
        Texture stage, piece;
        Rect stageAt, pieceAt;
        float pieceLeft, pieceRight, shadowX, shadowY, shadowWide;

        public DuelPanel(Kind kind)
        {
            this.kind = kind;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Set(ref float field, float value)
        {
            if (field == value) return;
            field = value;
            MarkDirtyRepaint();
        }

        /// <summary>How far a side leans for each pixel of height.</summary>
        public float Lean { get => lean; set => Set(ref lean, value); }
        /// <summary>Where the foot begins, down from the top (0: no foot).</summary>
        public float Foot { get => foot; set => Set(ref foot, value); }
        /// <summary>0: a plain panel, 1: a gold one.</summary>
        public float Gold { get => gold; set => Set(ref gold, Mathf.Clamp01(value)); }
        /// <summary>How bright what the window shows is (1: as it is).</summary>
        public float Bright { get => bright; set => Set(ref bright, Mathf.Round(Mathf.Max(0f, value) * 100f) / 100f); }
        /// <summary>White over the whole panel, 0 to 1.</summary>
        public float Flash { get => flash; set => Set(ref flash, Mathf.Clamp01(value)); }
        /// <summary>A thin cream line all round, 0 to 1 (a panel that waits for its picture).</summary>
        public float Edge { get => edge; set => Set(ref edge, Mathf.Clamp01(value)); }

        /// <summary>The light that crosses the window: how far it is, 0 to 1, and how strong.</summary>
        public void Glint(float at, float alpha)
        {
            if (alpha <= 0f && glintAlpha <= 0f) return;
            glint = at;
            glintAlpha = alpha;
            MarkDirtyRepaint();
        }

        /// <summary>What the window looks out on: the picture standing in `at` (the panel's own pixels), or without one covering the window.</summary>
        public void Stage(Texture picture, Rect at = default)
        {
            if (stage == picture && stageAt == at) return;
            stage = picture;
            stageAt = at;
            MarkDirtyRepaint();
        }

        /// <summary>The player's piece: a picture standing in `at`, seen between two heights of the panel's width, and the shadow at its feet
        /// (its middle and how wide it is).</summary>
        public void Piece(Texture picture, Rect at, float left, float right, float x, float y, float wide)
        {
            piece = picture;
            pieceAt = at;
            pieceLeft = left;
            pieceRight = right;
            shadowX = x;
            shadowY = y;
            shadowWide = wide;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float w = layout.width, h = layout.height;
            if (!(w > 8f) || !(h > 8f)) return;
            float pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint), low = foot > 0f && foot < h ? foot : h, rim = FrameGold * gold;
            ink.Begin(pixel);
            // the glow of a gold one and the shadow on the wall behind
            Slab(way, w, h, 0f, h, 0f);
            if (gold > 0f && kind != Kind.Versus)
            {
                var light = Glow;
                light.a = .30f * gold;
                ink.Fill(way, -6f, light, light, 0f, h, 46f);
                light.a = .42f * gold;
                ink.Fill(way, -1f, light, light, 0f, h, 18f);
            }
            var dark = Ink;
            dark.a = StageKit.Darkening(.5f);
            Slab(way, w, h, 7f, h + 8f, 0f, 6f);
            ink.Fill(way, 0f, dark, dark, 0f, h, 12f);
            Slab(way, w, h, 0f, h, 0f);
            if (rim > 0f) ink.Fill(way, 0f, GoldTop, GoldLow, 0f, h, pixel);
            // the window
            Slab(way, w, h, rim, low, rim);
            if (kind == Kind.Versus) Metals(w, h, low, pixel);
            else ink.Fill(way, 0f, Behind, Behind, 0f, h, pixel);
            ink.Send(context);
            // (the pictures a hair inside the panel's own line: a mesh's edge has saw teeth)
            Slab(way, w, h, Mathf.Max(rim, pixel), low, Mathf.Max(rim, pixel * .8f));
            if (stage != null && bright > 0f)
            {
                var at = stageAt;
                if (at.width <= 0f)
                {
                    float scale = Mathf.Max(w / stage.width, low / stage.height), sw = stage.width * scale, sh = stage.height * scale;
                    at = new Rect((w - sw) * .5f, (low - sh) * .5f, sw, sh);
                }
                LeanPicture.Cut(context, way, stage, at, new Color(bright, bright, bright, 1f));
            }
            if (piece != null && bright > 0f)
            {
                ink.Begin(pixel);
                Oval(shadowX, shadowY, shadowWide * .5f, shadowWide * .1f);
                var under = Ink;
                under.a = StageKit.Darkening(.62f * Mathf.Min(1f, bright));
                ink.Fill(cut, 0f, under, under, 0f, h, shadowWide * .13f);
                ink.Send(context);
                Between(way, cut, pieceLeft, pieceRight);
                LeanPicture.Cut(context, cut, piece, pieceAt, new Color(bright, bright, bright, 1f));
            }

            ink.Begin(pixel);
            // what lies over the window: the crossing light, its rim, the line at its foot
            if (glintAlpha > 0f && glint >= 0f && glint <= 1f)
            {
                float across = w - lean * h, from = -GlintWide + (across + GlintWide * 2f) * glint;
                Beam(from, from + GlintWide, glintAlpha, w, h, rim, low);
                Beam(from + GlintWide * 1.35f, from + GlintWide * 1.6f, glintAlpha * .7f, w, h, rim, low);
            }
            Slab(way, w, h, rim, low, rim);
            if (stageAt.width > 0f && kind != Kind.Versus)
            {
                // the wall goes dark towards the top
                Color shade = kind == Kind.Ours ? new Color32(38, 18, 6, 255) : new Color32(12, 10, 24, 255), clear = shade;
                shade.a = .62f * Mathf.Min(1f, bright);
                clear.a = 0f;
                ink.Fill(way, 0f, shade, clear, rim, low * .62f, .01f);
            }
            ink.Ring(way, 0f, 1.2f, Ink, pixel);
            if (kind != Kind.Versus && gold < 1f)
            {
                var top = kind == Kind.Ours ? OursRim : TheirsRim;
                top.a = 1f - gold;
                Slab(way, w, h, 0f, 1.8f, 0f);
                ink.Fill(way, 0f, top, top, 0f, h, pixel);
            }
            if (foot > 0f && foot < h)
            {
                float turned = kind == Kind.Versus ? 0f : gold;
                Slab(way, w, h, foot, h - rim, rim);
                ink.Fill(way, 0f, Color.Lerp(FootTop, GoldFootTop, turned), Color.Lerp(FootLow, GoldFootLow, turned), foot, h, pixel);
                if (kind != Kind.Versus)
                {
                    var line = Color.Lerp(kind == Kind.Ours ? OursLine : TheirsLine, GoldLine, gold);
                    line.a = Mathf.Max(gold, 1f - edge);
                    Slab(way, w, h, foot, foot + FootLine, rim);
                    if (line.a > 0f) ink.Fill(way, 0f, line, line, 0f, h, pixel);
                }
            }
            if (edge > 0f)
            {
                var line = OursRim;
                line.a = .42f * edge * (1f - gold);
                Slab(way, w, h, 0f, h, 0f);
                ink.Ring(way, 0f, 2f, line, pixel);
            }
            if (flash > 0f)
            {
                var white = Color.white;
                white.a = flash;
                Slab(way, w, h, 0f, h, 0f);
                ink.Fill(way, 0f, white, white, 0f, h, pixel);
            }
            ink.Send(context);
        }

        // The leaning box between two heights, `inset` in from its sides, moved `by` to the right.
        void Slab(List<Vector2> into, float w, float h, float y0, float y1, float inset, float by = 0f)
        {
            float side = inset * Mathf.Sqrt(1f + lean * lean);
            into.Clear();
            into.Add(new Vector2(lean * (h - y0) + side + by, y0));
            into.Add(new Vector2(w - lean * y0 - side + by, y0));
            into.Add(new Vector2(w - lean * y1 - side + by, y1));
            into.Add(new Vector2(lean * (h - y1) + side + by, y1));
        }

        // A band along the lean, from `a` to `b` across the foot, inside the window.
        void Beam(float a, float b, float alpha, float w, float h, float rim, float low)
        {
            float most = w - lean * h - rim;
            a = Mathf.Clamp(a, rim, most);
            b = Mathf.Clamp(b, rim, most);
            if (b - a < 1f) return;
            var white = Color.white;
            white.a = alpha;
            cut.Clear();
            cut.Add(new Vector2(lean * (h - rim) + a, rim));
            cut.Add(new Vector2(lean * (h - rim) + b, rim));
            cut.Add(new Vector2(lean * (h - low) + b, low));
            cut.Add(new Vector2(lean * (h - low) + a, low));
            ink.Fill(cut, 0f, white, white, 0f, h, Mathf.Min(8f, (b - a) * .5f));
        }

        void Metals(float w, float h, float low, float pixel)
        {
            ink.Fill(way, 0f, Metal[1], Metal[1], 0f, h, pixel);
            for (int i = 0; i + 1 < Metal.Length; i++)
            {
                // the sheen runs across the lean: each band's edges fall to the right
                float y0 = low * MetalAt[i], y1 = low * MetalAt[i + 1];
                Slab(cut, w, h, y0, y1, .4f);
                ink.Fill(cut, 0f, Metal[i], Metal[i + 1], y0, y1, .01f);
            }
        }

        void Oval(float x, float y, float rx, float ry)
        {
            cut.Clear();
            const int Points = 28;
            for (int i = 0; i < Points; i++)
            {
                float a = Mathf.PI * 2f * i / Points;
                cut.Add(new Vector2(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry));
            }
        }

        // The part of a convex shape between two upright lines.
        static readonly List<Vector2> half = new List<Vector2>();

        static void Between(List<Vector2> shape, List<Vector2> into, float left, float right)
        {
            Side(shape, half, left, 1f);
            Side(half, into, right, -1f);
        }

        static void Side(List<Vector2> shape, List<Vector2> into, float x, float way)
        {
            into.Clear();
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 p = shape[i], q = shape[(i + 1) % shape.Count];
                float a = (p.x - x) * way, b = (q.x - x) * way;
                if (a >= 0f) into.Add(p);
                if (a >= 0f != b >= 0f) into.Add(Vector2.Lerp(p, q, a / (a - b)));
            }
        }
    }
}

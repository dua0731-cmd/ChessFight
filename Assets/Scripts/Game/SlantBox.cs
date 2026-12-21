using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1129 (the approved PC lobby, 05_Claude_UI_Handoff): the leaned shapes of the lobby - the top tabs' highlight (about
    // 11 degrees), the mode ticket and the action buttons (about 10), the nameplate and the invite square - with the words
    // and icons upright over them. UI Toolkit has no skew, so the shape is drawn over the element's own box, which stays
    // the click area: a parallelogram whose top edge moves right and bottom edge left by tan(lean) * height / 2, as CSS
    // skewX(-lean) about the middle does. Painter2D draws the edges (anti-aliased); a gradient is a vertex-coloured quad
    // inside them. Pure drawing: it never takes the pointer.
    public sealed class SlantBox : VisualElement
    {
        public float Lean = 10f;                  // degrees; the top edge leans right
        public float Shift;                       // the shape moved right (the ticket's "inset: 0 -x 0 x")
        public Color Fill = Color.clear;          // a flat fill, or the gradient's first colour
        Color[] stops;                            // a gradient left to right (Gradient sets it)
        float[] stopsAt;
        public Color Edge = Color.clear;          // an inset border (the room button's white line)
        public float EdgeWidth;
        public Color Shadow = Color.clear;        // a hard shadow drawn under the shape
        public Vector2 ShadowOffset;
        public Color Bar = Color.clear;           // an inset bar down the left edge (the ticket's cyan, the nameplate's yellow)
        public float BarWidth;
        // Squares fading in towards the right edge (the match button and the ticket) or the bottom right corner (the tab).
        public Color Checker = Color.clear;
        public float CheckerCell, CheckerSpan, CheckerHeight;
        public bool CheckerCorner;
        // The small two-stroke spark over the top right corner (the selected tab, the invite square).
        public Color Spark = Color.clear;
        public float SparkSize;

        public SlantBox(float lean = 10f)
        {
            Lean = lean;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
        }

        public void Gradient(Color[] colors, float[] at)
        {
            stops = colors;
            stopsAt = at;
            if (colors != null && colors.Length > 0) Fill = colors[0];
            MarkDirtyRepaint();
        }

        public void Redraw() => MarkDirtyRepaint();

        float k, w, h;

        // A point of the unleaned box (x right, y down) where the leaned shape puts it.
        Vector2 P(float x, float y) => new Vector2(x + Shift + k * (h * .5f - y), y);

        void Draw(MeshGenerationContext context)
        {
            var box = contentRect;
            w = box.width; h = box.height;
            if (w <= 0f || h <= 0f || float.IsNaN(w) || float.IsNaN(h)) return;
            k = Mathf.Tan(Lean * Mathf.Deg2Rad);
            var p = context.painter2D;

            if (Shadow.a > 0f)
            {
                var o = ShadowOffset;
                p.fillColor = Shadow;
                p.BeginPath();
                p.MoveTo(P(0, 0) + o); p.LineTo(P(w, 0) + o); p.LineTo(P(w, h) + o); p.LineTo(P(0, h) + o);
                p.ClosePath();
                p.Fill();
            }

            if (stops != null && stops.Length > 1)
            {
                // The gradient's quads, then its two leaned sides stroked thin in their own colours for clean edges.
                for (int i = 0; i + 1 < stops.Length; i++)
                {
                    float x0 = w * stopsAt[i], x1 = w * stopsAt[i + 1];
                    var mesh = context.Allocate(4, 6);
                    mesh.SetNextVertex(Vert(P(x0, 0), stops[i]));
                    mesh.SetNextVertex(Vert(P(x1, 0), stops[i + 1]));
                    mesh.SetNextVertex(Vert(P(x1, h), stops[i + 1]));
                    mesh.SetNextVertex(Vert(P(x0, h), stops[i]));
                    mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
                    mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
                }
                p.lineWidth = 1.2f;
                p.strokeColor = stops[0];
                p.BeginPath(); p.MoveTo(P(0, 0)); p.LineTo(P(0, h)); p.Stroke();
                p.strokeColor = stops[stops.Length - 1];
                p.BeginPath(); p.MoveTo(P(w, 0)); p.LineTo(P(w, h)); p.Stroke();
            }
            else if (Fill.a > 0f)
            {
                p.fillColor = Fill;
                p.BeginPath();
                p.MoveTo(P(0, 0)); p.LineTo(P(w, 0)); p.LineTo(P(w, h)); p.LineTo(P(0, h));
                p.ClosePath();
                p.Fill();
            }

            if (Checker.a > 0f && CheckerCell > 1f) DrawChecker(p);

            if (Bar.a > 0f && BarWidth > 0f)
            {
                p.fillColor = Bar;
                p.BeginPath();
                p.MoveTo(P(0, 0)); p.LineTo(P(BarWidth, 0)); p.LineTo(P(BarWidth, h)); p.LineTo(P(0, h));
                p.ClosePath();
                p.Fill();
            }

            if (Edge.a > 0f && EdgeWidth > 0f)
            {
                float e = EdgeWidth * .5f;
                p.lineWidth = EdgeWidth;
                p.strokeColor = Edge;
                p.lineJoin = LineJoin.Miter;
                p.BeginPath();
                p.MoveTo(P(e, e)); p.LineTo(P(w - e, e)); p.LineTo(P(w - e, h - e)); p.LineTo(P(e, h - e));
                p.ClosePath();
                p.Stroke();
            }

            if (Spark.a > 0f && SparkSize > 0f)
            {
                // Two short strokes from a point just inside the top right corner, up and up-right (the mockup's "v").
                var at = P(w, 0) + new Vector2(-SparkSize * .38f, SparkSize * .22f);
                p.lineWidth = Mathf.Max(2f, SparkSize * .16f);
                p.lineCap = LineCap.Round;
                p.strokeColor = Spark;
                p.BeginPath(); p.MoveTo(at); p.LineTo(at + new Vector2(-SparkSize * .18f, -SparkSize * .78f)); p.Stroke();
                p.BeginPath(); p.MoveTo(at); p.LineTo(at + new Vector2(SparkSize * .62f, -SparkSize * .5f)); p.Stroke();
            }
        }

        // Every other square of a CheckerCell grid over the right CheckerSpan of the box (or its bottom right corner),
        // each as leaned as the shape and fading out away from the right edge (or the corner).
        void DrawChecker(Painter2D p)
        {
            float span = Mathf.Min(CheckerSpan > 0f ? CheckerSpan : w, w);
            float tall = CheckerHeight > 0f ? Mathf.Min(CheckerHeight, h) : h;
            float x0 = w - span, y0 = h - tall, c = CheckerCell;
            int cols = Mathf.CeilToInt(span / c), rows = Mathf.CeilToInt(tall / c);
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    if (((i + j) & 1) != 0) continue;
                    // from the right edge (and the bottom), so the corner square is always drawn
                    float right = w - i * c, left = Mathf.Max(x0, right - c);
                    float bottom = h - j * c, top = Mathf.Max(y0, bottom - c);
                    if (right - left < .5f || bottom - top < .5f) continue;
                    float fx = Mathf.Clamp01(((left + right) * .5f - x0) / span);
                    float fade = fx;
                    if (CheckerCorner)
                    {
                        float fy = Mathf.Clamp01(((top + bottom) * .5f - y0) / tall);
                        fade = Mathf.Clamp01((fx + fy) * .5f * 1.3f - .15f);
                    }
                    var color = Checker;
                    color.a *= fade;
                    if (color.a < .01f) continue;
                    p.fillColor = color;
                    p.BeginPath();
                    p.MoveTo(P(left, top)); p.LineTo(P(right, top)); p.LineTo(P(right, bottom)); p.LineTo(P(left, bottom));
                    p.ClosePath();
                    p.Fill();
                }
        }

        static Vertex Vert(Vector2 at, Color color) => new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = color };

        public static Color Hex(uint rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);
    }

    // R1129: a small flat mark drawn from a polygon in fractions of its box - the mockup's clip-path sparks (the orange
    // one on the selected tab, the yellow one on the invite square), with an optional hard shadow under it.
    public sealed class PolyMark : VisualElement
    {
        readonly Vector2[] points;
        public Color Color;
        public Color ShadowColor = Color.clear;
        public Vector2 ShadowOffset;

        // Pairs of percentages, as CSS writes clip-path: polygon(x% y%, ...).
        public PolyMark(Color color, params float[] percents)
        {
            Color = color;
            points = new Vector2[percents.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new Vector2(percents[2 * i] / 100f, percents[2 * i + 1] / 100f);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f || points.Length < 3) return;
            var p = context.painter2D;
            if (ShadowColor.a > 0f) Fill(p, ShadowColor, ShadowOffset, r.size);
            Fill(p, Color, Vector2.zero, r.size);
        }

        void Fill(Painter2D p, Color color, Vector2 offset, Vector2 size)
        {
            p.fillColor = color;
            p.BeginPath();
            p.MoveTo(Vector2.Scale(points[0], size) + offset);
            for (int i = 1; i < points.Length; i++) p.LineTo(Vector2.Scale(points[i], size) + offset);
            p.ClosePath();
            p.Fill(FillRule.NonZero);
        }
    }
}

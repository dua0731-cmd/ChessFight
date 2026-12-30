using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // The leaning plate of the lobby's bottom right (the user 2026-12-23, with a picture: "모양만 이런식으로 맞춰주고 모서리 부분은 아주
    // 약간만 뭉툭하게"): a parallelogram whose sides lean right, its corners blunted by a few pixels. A UI Toolkit box is always
    // upright, so the face is drawn here behind the element's children; the element keeps its upright box for the layout and the press.
    // Its colours stay in the style sheet (NetworkHud.uss .lb-slant): the face is -unity-background-image-tint-color, which nothing
    // else draws while there is no picture, and the edge is border-color at a border width of 0. So hover, press, off and the change
    // between them are the style sheet's as on every flat button.
    public sealed class SlantPlate
    {
        // How far a side leans for each pixel of height. Plates over one another in line with this make one leaning block (the uss).
        public const float Lean = .176f, Corner = 1.5f;
        const string ClassName = "lb-slant";
        const int ArcSteps = 5;
        // The chequers of a racing flag at a plate's right end, leaning with it: this many rows, gone to the left in so many columns.
        public const int ChequerRows = 6;
        const int ChequerColumns = 7;
        static readonly Color Chequer = new Color32(74, 40, 8, 255);

        readonly VisualElement owner, rim;
        readonly List<Vector2> path = new List<Vector2>();
        Color face, edge;

        public bool Chequered;

        // Which of the chequers are the dark ones, counted from the plate's bottom right: its top right one is.
        public static bool Dark(int column, int row) => ((column + row) & 1) == 1;

        public Color Face => owner.resolvedStyle.unityBackgroundImageTintColor;

        // `edgeOver`: the edge over the children too, for a plate with a picture that reaches its sides.
        public static SlantPlate On(VisualElement element, bool edgeOver = false) => element == null ? null : new SlantPlate(element, edgeOver);

        SlantPlate(VisualElement owner, bool edgeOver)
        {
            this.owner = owner;
            owner.AddToClassList(ClassName);
            owner.generateVisualContent += DrawFace;
            rim = owner;
            if (edgeOver)
            {
                rim = new VisualElement { pickingMode = PickingMode.Ignore };
                LobbyArt.Fill(rim);
                owner.Add(rim);
            }
            rim.generateVisualContent += DrawEdge;
            owner.schedule.Execute(Follow).Every(16);
        }

        // The colours run on by themselves (the style's transition); drawn again whenever they did.
        void Follow()
        {
            if (Face == face && owner.resolvedStyle.borderTopColor == edge) return;
            owner.MarkDirtyRepaint();
            rim.MarkDirtyRepaint();
            face = Face;
            edge = owner.resolvedStyle.borderTopColor;
        }

        void DrawFace(MeshGenerationContext context)
        {
            float w = owner.layout.width, h = owner.layout.height;
            if (!Outline(path, w, h, .5f)) return;
            var p = context.painter2D;
            p.fillColor = Face;
            Trace(p);
            p.Fill();
            // (not on a plate that is off: its face is dark already)
            if (Chequered && owner.enabledInHierarchy) DrawChequers(context, w, h);
        }

        readonly Shapes chequers = new Shapes();
        readonly List<Vector2> cell = new List<Vector2>();

        void DrawChequers(MeshGenerationContext context, float w, float h)
        {
            float size = h / ChequerRows, right = w - Lean * h;
            chequers.Clear();
            for (int j = 0; j < ChequerRows; j++)
                for (int i = 0; i < ChequerColumns; i++)
                {
                    if (!Dark(i, j)) continue;
                    var colour = Chequer;
                    colour.a = StageKit.Darkening(.24f * (1f - i / (float)ChequerColumns));
                    float x = right - i * size, y = h - j * size, lean = Lean * size;
                    cell.Clear();
                    cell.Add(new Vector2(x + lean * (j + 1) - size, y - size));
                    cell.Add(new Vector2(x + lean * (j + 1), y - size));
                    cell.Add(new Vector2(x + lean * j, y));
                    cell.Add(new Vector2(x + lean * j - size, y));
                    if (i == 0 || j == 0 || j == ChequerRows - 1) Keep(cell, path);
                    chequers.Add(cell, colour);
                }
            chequers.Send(context);
        }

        void DrawEdge(MeshGenerationContext context)
        {
            float w = owner.layout.width, h = owner.layout.height;
            if (!Outline(path, w, h, .5f)) return;
            var p = context.painter2D;
            p.strokeColor = owner.resolvedStyle.borderTopColor;
            p.lineWidth = 1f;
            Trace(p);
            p.Stroke();
        }

        void Trace(Painter2D p)
        {
            p.BeginPath();
            p.MoveTo(path[0]);
            for (int i = 1; i < path.Count; i++) p.LineTo(path[i]);
            p.ClosePath();
        }

        // The plate's outline in a w x h box, `inset` pixels in, clockwise on the screen. False while the box has no size yet.
        public static bool Outline(List<Vector2> into, float w, float h, float inset)
        {
            into.Clear();
            if (float.IsNaN(w) || float.IsNaN(h) || h < 8f || w < h * Lean + 16f) return false;
            float side = inset * Mathf.Sqrt(1f + Lean * Lean), far = Lean * (h - inset), near = Lean * inset, r = Mathf.Max(0f, Corner - inset);
            Vector2 a = new Vector2(far + side, inset), b = new Vector2(w - near - side, inset),
                    c = new Vector2(w - far - side, h - inset), d = new Vector2(near + side, h - inset);
            Round(into, d, a, b, r);
            Round(into, a, b, c, r);
            Round(into, b, c, d, r);
            Round(into, c, d, a, r);
            return true;
        }

        static void Round(List<Vector2> into, Vector2 from, Vector2 corner, Vector2 to, float r)
        {
            Vector2 u = (from - corner).normalized, v = (to - corner).normalized;
            float half = Mathf.Acos(Mathf.Clamp(Vector2.Dot(u, v), -1f, 1f)) * .5f;
            var middle = corner + (u + v).normalized * (r / Mathf.Sin(half));
            Vector2 start = corner + u * (r / Mathf.Tan(half)) - middle, end = corner + v * (r / Mathf.Tan(half)) - middle;
            for (int i = 0; i <= ArcSteps; i++)
                into.Add(middle + (Vector2)Vector3.Slerp(start, end, i / (float)ArcSteps));
        }

        // A picture cut to the plate: `at` is where the picture's own box (w x h) lies in the plate's (plate), and the picture fills
        // that box, cropped if `crop`. `share`: how much of it shows at each share of its width (all of it without one); the plate's own
        // face shows for the rest. Called from the picture element's own drawing.
        public static void Picture(MeshGenerationContext context, Texture picture, Rect at, Vector2 plate, bool crop, System.Func<float, float> share = null)
        {
            if (picture == null || at.width < 2f || at.height < 2f || !Outline(whole, plate.x, plate.y, .5f)) return;
            int strips = share == null ? 1 : Strips;
            for (int s = 0; s < strips; s++)
            {
                shape.Clear();
                shape.AddRange(whole);
                Cut(shape, at.xMin + at.width * s / strips, 1f);
                if (s < strips - 1) Cut(shape, at.xMin + at.width * (s + 1) / strips, -1f);
                Strip(context, picture, at, crop, share);
            }
        }

        const int Strips = 36;

        static void Strip(MeshGenerationContext context, Texture picture, Rect at, bool crop, System.Func<float, float> share)
        {
            int n = shape.Count;
            if (n < 3) return;
            float acrossShare = 1f, downShare = 1f;
            if (crop)
            {
                float scale = Mathf.Max(at.width / picture.width, at.height / picture.height);
                acrossShare = at.width / (picture.width * scale);
                downShare = at.height / (picture.height * scale);
            }
            var mesh = context.Allocate(n, (n - 2) * 3, picture);
            var region = mesh.uvRegion;
            foreach (var point in shape)
            {
                float x = (point.x - at.x) / at.width, y = (point.y - at.y) / at.height;
                var uv = new Vector2(.5f + (x - .5f) * acrossShare, .5f - (y - .5f) * downShare);
                var tint = Color.white;
                if (share != null) tint.a = share(Mathf.Clamp01(x));
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(point.x - at.x, point.y - at.y, Vertex.nearZ), tint = tint,
                    uv = new Vector2(region.x + uv.x * region.width, region.y + uv.y * region.height)
                });
            }
            for (int i = 1; i < n - 1; i++) { mesh.SetNextIndex(0); mesh.SetNextIndex((ushort)i); mesh.SetNextIndex((ushort)(i + 1)); }
        }

        static readonly List<Vector2> whole = new List<Vector2>(), shape = new List<Vector2>(), kept = new List<Vector2>();

        // Only what lies inside an outline that goes clockwise on the screen.
        public static void Keep(List<Vector2> points, List<Vector2> outline)
        {
            for (int k = 0; k < outline.Count && points.Count > 0; k++)
            {
                Vector2 from = outline[k], along = outline[(k + 1) % outline.Count] - from;
                float Side(Vector2 p) => along.x * (p.y - from.y) - along.y * (p.x - from.x);
                kept.Clear();
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 a = points[i], b = points[(i + 1) % points.Count];
                    float sa = Side(a), sb = Side(b);
                    if (sa >= 0f) kept.Add(a);
                    if (sa >= 0f != sb >= 0f) kept.Add(Vector2.Lerp(a, b, sa / (sa - sb)));
                }
                points.Clear();
                points.AddRange(kept);
            }
        }

        // Many small flat shapes drawn as one mesh.
        public sealed class Shapes
        {
            readonly List<Vertex> corners = new List<Vertex>();
            readonly List<ushort> order = new List<ushort>();

            public void Clear() { corners.Clear(); order.Clear(); }

            // A convex shape, clockwise on the screen.
            public void Add(List<Vector2> shape, Color colour)
            {
                int first = corners.Count;
                if (shape.Count < 3 || first + shape.Count > 65000) return;
                Color32 tint = colour;
                foreach (var p in shape) corners.Add(new Vertex { position = new Vector3(p.x, p.y, Vertex.nearZ), tint = tint });
                for (int i = 1; i < shape.Count - 1; i++) { order.Add((ushort)first); order.Add((ushort)(first + i)); order.Add((ushort)(first + i + 1)); }
            }

            public void Send(MeshGenerationContext context)
            {
                if (order.Count == 0) return;
                var mesh = context.Allocate(corners.Count, order.Count);
                foreach (var corner in corners) mesh.SetNextVertex(corner);
                foreach (var index in order) mesh.SetNextIndex(index);
            }
        }

        // Only what lies right of x (side 1) or left of it (-1).
        static void Cut(List<Vector2> points, float x, float side)
        {
            kept.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Count];
                bool ina = (a.x - x) * side >= 0f, inb = (b.x - x) * side >= 0f;
                if (ina) kept.Add(a);
                if (ina != inb) kept.Add(Vector2.Lerp(a, b, (x - a.x) / (b.x - a.x)));
            }
            points.Clear();
            points.AddRange(kept);
        }
    }
}

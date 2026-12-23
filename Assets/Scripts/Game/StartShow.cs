using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // What 매칭 시작 sets off over the lobby's leaning block when it is pressed (R1140): StartNet in 폰 러쉬, SwordCut in 소드 파이트. A layer
    // over the plates that draws for about a second and takes no press, so 매칭 취소 is there at once under it.
    public abstract class StartShow : VisualElement
    {
        protected readonly VisualElement Row;
        readonly VisualElement[] plates;
        readonly List<Vector2>[] outlines;
        readonly Rect[] inner;
        readonly List<Vector2> piece = new List<Vector2>();
        protected readonly SlantPlate.Shapes Shapes = new SlantPlate.Shapes();
        float began = -1f, held = -1f;

        protected abstract float Length { get; }
        // Seconds since the press; the block of plates in this layer's pixels.
        protected abstract void Paint(float t, float left, float top, float right, float foot);
        // Every frame while it runs; and once with done, when it is over.
        protected virtual void Step(float t, bool done) { }

        // `row`: the buttons' row; `plates`: every leaning plate of the block, in the row or beside it.
        protected StartShow(VisualElement row, VisualElement[] plates)
        {
            Row = row;
            this.plates = plates;
            outlines = new List<Vector2>[plates.Length];
            inner = new Rect[plates.Length];
            for (int i = 0; i < plates.Length; i++) outlines[i] = new List<Vector2>();
            pickingMode = PickingMode.Ignore;
            LobbyArt.Fill(this);
            style.display = DisplayStyle.None;
            generateVisualContent += Draw;
            schedule.Execute(Tick).Every(16);
        }

        public void Throw() { began = Time.unscaledTime; held = -1f; style.display = DisplayStyle.Flex; BringToFront(); MarkDirtyRepaint(); }

        // Held at a moment, for pictures; less than 0 puts it away.
        public void Hold(float seconds) { Throw(); held = seconds; if (seconds < 0f) End(); }

        void End() { began = held = -1f; style.display = DisplayStyle.None; Step(Length, true); }

        float Now => held >= 0f ? held : Time.unscaledTime - began;

        void Tick()
        {
            if (began < 0f) return;
            if (held < 0f && Now > Length) { End(); return; }
            Step(Now, false);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (began < 0f || Row == null || Row.layout.height < 8f) return;
            float foot = Row.layout.yMax, top = foot, left = Row.layout.xMax, right = Row.layout.xMin;
            for (int i = 0; i < plates.Length; i++)
            {
                outlines[i].Clear();
                var plate = plates[i];
                if (plate == null || plate.resolvedStyle.display == DisplayStyle.None) continue;
                var at = plate.layout.position + (plate.parent == Row ? Row.layout.position : Vector2.zero);
                var size = plate.layout.size;
                if (!SlantPlate.Outline(outlines[i], size.x, size.y, .5f)) continue;
                for (int k = 0; k < outlines[i].Count; k++) outlines[i][k] += at;
                float side = SlantPlate.Lean * size.y + SlantPlate.Corner;
                inner[i] = new Rect(at.x + side, at.y + SlantPlate.Corner, size.x - side * 2f, size.y - SlantPlate.Corner * 2f);
                top = Mathf.Min(top, at.y);
                left = Mathf.Min(left, at.x);
                right = Mathf.Max(right, at.x + size.x);
            }
            if (top >= foot) return;
            Shapes.Clear();
            Paint(Now, left, top, right, foot);
            Shapes.Send(context);
        }

        // Every plate's whole face.
        protected void Wash(Color colour)
        {
            foreach (var outline in outlines) if (outline.Count > 0) Shapes.Add(outline, colour);
        }

        protected void Free(Color colour, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            piece.Clear();
            piece.Add(a); piece.Add(b); piece.Add(c); piece.Add(d);
            Shapes.Add(piece, colour);
        }

        // A four-cornered piece (clockwise on the screen), only where a plate is under it.
        protected void OnPlates(Color colour, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float x0 = Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)), x1 = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x)),
                  y0 = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)), y1 = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
            for (int i = 0; i < plates.Length; i++)
            {
                if (outlines[i].Count == 0) continue;
                var box = inner[i];
                float side = SlantPlate.Lean * box.height + SlantPlate.Corner * 3f;
                if (x1 < box.xMin - side || x0 > box.xMax + side || y1 < box.yMin - SlantPlate.Corner || y0 > box.yMax + SlantPlate.Corner) continue;
                piece.Clear();
                piece.Add(a); piece.Add(b); piece.Add(c); piece.Add(d);
                if (!(x0 >= box.xMin && x1 <= box.xMax && y0 >= box.yMin && y1 <= box.yMax)) SlantPlate.Keep(piece, outlines[i]);
                Shapes.Add(piece, colour);
            }
        }

        // A straight line as thick as `wide`, as OnPlates.
        protected void Line(Color colour, Vector2 a, Vector2 b, float wide)
        {
            var along = (b - a).normalized * (wide * .5f);
            var across = new Vector2(-along.y, along.x);
            OnPlates(colour, a - across, b - across, b + across, a + across);
        }
    }

}

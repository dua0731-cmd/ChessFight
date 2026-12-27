using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: a piece's face in a gold hexagon - who sits in a room's seat, who fights in a match's list. The picture is cut by the hexagon
    // itself (a mesh with the picture on it: USS cuts only boxes). An empty one is a dim ring.
    public sealed class HexFace : VisualElement
    {
        static readonly Vector2[] Corners = { new Vector2(.25f, .03f), new Vector2(.75f, .03f), new Vector2(1f, .5f), new Vector2(.75f, .97f), new Vector2(.25f, .97f), new Vector2(0f, .5f) };
        static readonly Color GoldTop = new Color32(255, 231, 160, 255), GoldLow = new Color32(184, 131, 44, 255),
            DimTop = new Color32(107, 81, 56, 255), DimLow = new Color32(58, 39, 22, 255),
            PaleTop = new Color32(255, 233, 189, 255), PaleLow = new Color32(192, 138, 69, 255),
            DarkTop = new Color32(91, 61, 37, 255), DarkLow = new Color32(26, 15, 8, 255);
        // How tall the picture stands in the hexagon and how far it is let down, shares of the height.
        const float Tall = .96f, Down = .07f;

        readonly PlateInk ink = new PlateInk();
        readonly List<Vector2> way = new List<Vector2>();
        static readonly Rect Whole = new Rect(0f, 0f, 1f, 1f);
        Texture picture;
        Rect part = Whole;
        bool pale;

        public HexFace()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The face shown (null: an empty ring), on a pale ground for a white piece and a dark one for a black.</summary>
        public void Set(Texture face, bool paleGround) => Set(face, paleGround, Whole);

        /// <summary>Only a part of the picture (shares of it, from its top left), as large as the whole one would be.</summary>
        public void Set(Texture face, bool paleGround, Rect shown)
        {
            if (picture == face && pale == paleGround && part == shown) return;
            picture = face;
            pale = paleGround;
            part = shown;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height;
            if (!(w > 1f) || !(h > 1f)) return;
            float pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
            way.Clear();
            foreach (var c in Corners) way.Add(new Vector2(c.x * w, c.y * h));
            bool on = picture != null;
            float ring = Mathf.Max(1.2f, h * .058f);
            ink.Begin(pixel);
            ink.Fill(way, 0f, on ? GoldTop : DimTop, on ? GoldLow : DimLow, 0f, h, pixel);
            ink.Fill(way, ring, on && pale ? PaleTop : DarkTop, on && pale ? PaleLow : DarkLow, 0f, h, pixel);
            ink.Send(context);
            if (!on) return;
            // the same hexagon a ring's width in, the picture on it (its own rim is clear, so past its sides nothing shows)
            float inX = 1f - ring * 2.2f / w, inY = 1f - ring * 2f / h, size = h * Tall;
            for (int i = 0; i < way.Count; i++) way[i] = new Vector2(w * .5f + (way[i].x - w * .5f) * inX, h * .5f + (way[i].y - h * .5f) * inY);
            float x = (w - size) * .5f, y = (h - size) * .5f + (part == Whole ? h * Down : 0f), wide = size / part.width, tall = size / part.height;
            LeanPicture.Cut(context, way, picture, new Rect(x - part.x * wide, y - part.y * tall, wide, tall), Color.white);
        }
    }
}

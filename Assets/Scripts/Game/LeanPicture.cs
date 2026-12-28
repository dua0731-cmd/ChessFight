using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: a picture cut to the plates' lean, covering its box (USS cuts only upright boxes), with a thin line round it so the cut's
    // edge is clean.
    public sealed class LeanPicture : VisualElement
    {
        readonly PlateInk ink = new PlateInk();
        readonly List<Vector2> way = new List<Vector2>();
        Texture picture;
        Color line = new Color32(14, 6, 1, 255);
        float wide = 1.2f, zoom = 1f;

        public LeanPicture()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public Texture Picture
        {
            get => picture;
            set { if (picture != value) { picture = value; MarkDirtyRepaint(); } }
        }

        /// <summary>How much larger than its box the picture stands (one with a frame of its own: the frame falls outside).</summary>
        public float Zoom
        {
            get => zoom;
            set { if (zoom != value) { zoom = value; MarkDirtyRepaint(); } }
        }

        /// <summary>The line round it.</summary>
        public void Line(Color colour, float width)
        {
            if (line == colour && wide == width) return;
            line = colour;
            wide = width;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height, lean = h * SlantPlate.Lean;
            if (picture == null || !(w > lean + 1f) || !(h > 1f)) return;
            way.Clear();
            way.Add(new Vector2(lean, 0f));
            way.Add(new Vector2(w, 0f));
            way.Add(new Vector2(w - lean, h));
            way.Add(new Vector2(0f, h));
            // covering the box: the longer way of the picture runs over it
            float scale = Mathf.Max(w / picture.width, h / picture.height) * zoom, pw = picture.width * scale, ph = picture.height * scale;
            Cut(context, way, picture, new Rect((w - pw) * .5f, (h - ph) * .5f, pw, ph), Color.white);
            ink.Begin(1f / Mathf.Max(.5f, scaledPixelsPerPoint));
            ink.Ring(way, 0f, wide, line, 1f / Mathf.Max(.5f, scaledPixelsPerPoint));
            ink.Send(context);
        }

        /// <summary>The picture, standing in `box`, inside a convex path that runs clockwise on the screen.</summary>
        public static void Cut(MeshGenerationContext context, List<Vector2> path, Texture picture, Rect box, Color tint)
        {
            if (picture == null || path.Count < 3 || box.width <= 0f || box.height <= 0f) return;
            var mesh = context.Allocate(path.Count, (path.Count - 2) * 3, picture);
            var region = mesh.uvRegion;
            foreach (var p in path)
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(p.x, p.y, Vertex.nearZ), tint = tint,
                    uv = new Vector2(region.x + (p.x - box.x) / box.width * region.width, region.y + (1f - (p.y - box.y) / box.height) * region.height)
                });
            for (int i = 1; i < path.Count - 1; i++) { mesh.SetNextIndex(0); mesh.SetNextIndex((ushort)i); mesh.SetNextIndex((ushort)(i + 1)); }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1185: how far something has come, as a row of a chessboard's squares in two ambers that lean as the plates do (a challenge, a
    // course being loaded). A mesh: USS has neither a repeating pattern nor a slant.
    public sealed class SquaresBar : VisualElement
    {
        static readonly Color Trough = new Color32(16, 8, 3, 255), Dark = new Color32(255, 169, 31, 255), Light = new Color32(255, 213, 100, 255);

        readonly PlateInk ink = new PlateInk();
        readonly List<Vector2> way = new List<Vector2>();
        float share;

        public SquaresBar(string classes = "")
        {
            pickingMode = PickingMode.Ignore;
            foreach (var c in classes.Split(' ')) if (c.Length > 0) AddToClassList(c);
            generateVisualContent += Draw;
        }

        /// <summary>From 0 to 1.</summary>
        public float Share
        {
            get => share;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, share)) return;
                share = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            float w = contentRect.width, h = contentRect.height, lean = h * SlantPlate.Lean, pixel = 1f / Mathf.Max(.5f, scaledPixelsPerPoint);
            if (!(w > lean + 2f) || !(h > 1f)) return;
            ink.Begin(pixel);
            Band(0f, w - lean, h, lean);
            ink.Fill(way, 0f, Trough, Trough, 0f, h, pixel);
            float line = h > 7f ? 1.5f : 1f, tall = h - line * 2f, end = (w - lean - line * 2f) * share;
            for (int i = 0; i * tall < end; i++)
            {
                Band(line + i * tall, Mathf.Min(tall, end - i * tall) + (i * tall + tall < end ? pixel * .5f : 0f), h, lean);
                Trim(line, h, lean);
                ink.Fill(way, 0f, i % 2 == 0 ? Dark : Light, i % 2 == 0 ? Dark : Light, 0f, h, pixel);
            }
            ink.Send(context);
        }

        // A piece of the row, `at` along the foot, as tall as the bar.
        void Band(float at, float wide, float h, float lean)
        {
            way.Clear();
            way.Add(new Vector2(at + lean, 0f));
            way.Add(new Vector2(at + wide + lean, 0f));
            way.Add(new Vector2(at + wide, h));
            way.Add(new Vector2(at, h));
        }

        // Off the trough's own line at the top and the foot, along the slant.
        void Trim(float line, float h, float lean)
        {
            float slide = lean * line / h;
            way[0] += new Vector2(-slide, line);
            way[1] += new Vector2(-slide, line);
            way[2] += new Vector2(slide, -line);
            way[3] += new Vector2(slide, -line);
        }
    }
}

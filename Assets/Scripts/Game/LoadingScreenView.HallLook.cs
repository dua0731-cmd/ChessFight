using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1147 (2026-12-23, the user before the Steam release: these screens in the look the lobby and the matching got): what
    // the drawn screens of the entrance share with the lobby (NetworkHud.uss) - the course reveal and Sword Fight's piece
    // pick draw their plates in code, so their colours are here and not in the style sheet. The hall behind is HallBehind.
    public sealed partial class LoadingScreenView
    {
        static readonly Color HallWhite = new Color32(255, 247, 234, 255), HallSoft = new Color32(214, 190, 150, 255), HallPale = new Color32(202, 184, 158, 255),
                              HallGold = new Color32(209, 162, 74, 255), HallGoldText = new Color32(233, 188, 99, 255),
                              HallWalnut = new Color32(43, 30, 21, 255), HallRow = new Color32(31, 23, 17, 255), HallWell = new Color32(24, 15, 10, 255),
                              // what is chosen: cream, with its own dark inks
                              HallCream = new Color32(249, 226, 178, 255), HallInk = new Color32(54, 31, 17, 255), HallInkSoft = new Color32(98, 66, 38, 255),
                              HallButtonInk = new Color32(44, 27, 14, 255), HallReady = new Color32(150, 214, 140, 255), HallLate = new Color32(255, 150, 120, 255);
        // over the hall's picture, so what stands in front reads
        static readonly Color HallShade = new Color(12 / 255f, 7 / 255f, 5 / 255f, .42f);

        // A headline in the lobby's lettering: the title face.
        static Label Headline(Label label)
        {
            RuntimePanels.Display(label);
            return label;
        }

        // R1185: the screen's title on an ivory plate at the top left ("ld-title", Walnut.uss).
        static VisualElement WoodTitle(VisualElement parent, string title)
        {
            var plate = Box("ld-title wn");
            plate.Add(Headline(Text(title, "ld-title-word")));
            parent.Add(plate);
            return plate;
        }

        // The mode's medal, its name and the match's size on an ebony plate at the top right.
        static VisualElement ModeTag(VisualElement parent, bool sword, out Label size)
        {
            var plate = Box("ld-tag wn");
            var medal = Box("ld-tag-medal");
            var picture = Resources.Load<Texture2D>("Menu/ModeIcon_" + (sword ? "SwordFight" : "PawnRush"));
            if (picture != null) medal.style.backgroundImage = new StyleBackground(picture);
            plate.Add(medal);
            plate.Add(Headline(Text(sword ? Loc.T("소드 파이트") : Loc.T("폰 러쉬"), "ld-tag-mode")));
            plate.Add(size = Text("", "ld-tag-size"));
            parent.Add(plate);
            return plate;
        }

        // The mode, a thin line and the match's size over the screen's title: the head of both screens, at (x, y).
        VisualElement HallHead(VisualElement parent, float x, float y, string mode, string title, float titleSize, out Label size)
        {
            var head = RBox(parent, x, y, 760f, 74f);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            head.Add(line);
            RPlace(line, 0f, 0f, 760f, 20f);
            Word(line, mode, HallWhite);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.width = 1f;
            bar.style.height = 13f;
            bar.style.marginLeft = bar.style.marginRight = 10f;
            bar.style.backgroundColor = new Color(HallWhite.r, HallWhite.g, HallWhite.b, .4f);
            line.Add(bar);
            size = Word(line, "", HallGoldText);
            var name = Headline(Left(RLabel(head, title, titleSize, HallWhite, false)));
            RPlace(name, 0f, 22f, 760f, titleSize * 1.25f);
            name.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 4f, color = new Color(0f, 0f, 0f, .6f) };
            return head;
        }

        static Label Word(VisualElement line, string text, Color color)
        {
            var label = Bold(RLabel(line, text, 15f, color, false));
            label.style.position = Position.Relative;
            return label;
        }

        // The text in `size`, smaller when that is wider than `room` (another language's names), down to `smallest`; one that
        // would have to be smaller still goes on two lines in it when `lines` is on (the label's box must have the height).
        // True: on two lines.
        static bool Fit(TextElement label, string text, float size, float room, float smallest, bool lines = false)
        {
            float fit = size, at = label.resolvedStyle.fontSize;
            bool two = false;
            if (label.panel != null && at > 0f && !string.IsNullOrEmpty(text))
            {
                float wide = label.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * size / at;
                // (a hair less than the exact share: glyphs are set on whole pixels)
                if (wide > room) fit = Mathf.Max(smallest, size * room / wide * .985f);
                two = lines && wide * smallest / size > room;
            }
            label.style.fontSize = fit;
            if (lines) label.style.whiteSpace = two ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            return two;
        }

        // A label's words in `size`, or as much smaller as they need to be `room` wide: measured over the first frames after they or the room
        // change (the first still know the face it had before its style came in), then left alone.
        sealed class Fitted
        {
            public string Text;
            public float Size, Room;
            public int Frames;
        }

        static void SayFit(Label label, string text, float size, float room, float smallest)
        {
            if (!(label.userData is Fitted now)) label.userData = now = new Fitted();
            text = text ?? "";
            if (now.Text != text || Mathf.Abs(now.Size - size) > .05f || Mathf.Abs(now.Room - room) > .5f)
            {
                if (now.Text != text) label.text = text;
                now.Text = text;
                now.Size = size;
                now.Room = room;
                now.Frames = 0;
            }
            if (now.Frames >= FitFrames) return;
            if (label.panel == null || !(label.resolvedStyle.fontSize > 1f)) { label.style.fontSize = size; return; }
            now.Frames++;
            Fit(label, text, size, room, smallest);
        }

        // A leaning panel's ivory frame: a line along its edge and a hair line inside it, both parallel to its sides.
        sealed class RFrame : VisualElement
        {
            const float Inner = 1f, InnerAlpha = .55f;

            // how far inside the hair line runs; 0: only the outer line
            readonly float gap;
            float lean, wide;
            Color color;

            static readonly List<Vector2> Shape = new List<Vector2>(4), Near = new List<Vector2>(4), Far = new List<Vector2>(4);

            public RFrame(float lean, float wide, Color color, float gap = 9f)
            {
                this.gap = gap;
                this.lean = lean;
                this.wide = wide;
                this.color = color;
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void SetLean(float value)
            {
                if (value == lean) return;
                lean = value;
                MarkDirtyRepaint();
            }

            public void Set(float width, Color value)
            {
                if (width == wide && value == color) return;
                wide = width;
                color = value;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                float w = layout.width, h = layout.height;
                if (float.IsNaN(w) || float.IsNaN(h) || w <= 0f || h <= 0f) return;
                float pixel = RSlant.PixelOf(this, w);
                Shape.Clear();
                Shape.Add(new Vector2(lean, 0f));
                Shape.Add(new Vector2(w, 0f));
                Shape.Add(new Vector2(w - lean, h));
                Shape.Add(new Vector2(0f, h));
                Line(context, 0f, wide, 1f, pixel);
                if (gap > 0f) Line(context, -gap, Inner, InnerAlpha, pixel);
            }

            // A line `thick` wide along the outline moved `at` outwards, a pixel's fade on both its sides (as RSlant's edges).
            void Line(MeshGenerationContext context, float at, float thick, float alpha, float pixel)
            {
                Color solid = color, clear = color;
                solid.a *= alpha;
                clear.a = 0f;
                float half = Mathf.Max(0f, thick - pixel) / 2f;
                Ring(context, at - half - pixel, at - half, clear, solid);
                if (half > 0f) Ring(context, at - half, at + half, solid, solid);
                Ring(context, at + half, at + half + pixel, solid, clear);
            }

            static void Ring(MeshGenerationContext context, float from, float to, Color a, Color b)
            {
                Push(Shape, Near, from);
                Push(Shape, Far, to);
                Band(context, Near, Far, a, b);
            }

            // The band between two outlines of as many corners, its colour running from `a` on the near one to `b`.
            static void Band(MeshGenerationContext context, List<Vector2> near, List<Vector2> far, Color a, Color b)
            {
                int n = near.Count;
                var mesh = context.Allocate(2 * n, n * 6);
                Color32 ca = a, cb = b;
                for (int k = 0; k < n; k++) mesh.SetNextVertex(new Vertex { position = new Vector3(near[k].x, near[k].y, Vertex.nearZ), tint = ca });
                for (int k = 0; k < n; k++) mesh.SetNextVertex(new Vertex { position = new Vector3(far[k].x, far[k].y, Vertex.nearZ), tint = cb });
                for (int k = 0; k < n; k++)
                {
                    ushort i0 = (ushort)k, i1 = (ushort)((k + 1) % n), o0 = (ushort)(n + k), o1 = (ushort)(n + (k + 1) % n);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i0);
                    mesh.SetNextIndex(o1);
                    mesh.SetNextIndex(i1);
                }
            }

            // the outline with every edge moved out by `by` (clockwise with y down: an edge's outward side is its left)
            static void Push(List<Vector2> shape, List<Vector2> into, float by)
            {
                into.Clear();
                int n = shape.Count;
                for (int k = 0; k < n; k++)
                {
                    Vector2 prev = (shape[k] - shape[(k + n - 1) % n]).normalized, next = (shape[(k + 1) % n] - shape[k]).normalized;
                    Vector2 a = new Vector2(prev.y, -prev.x), b = new Vector2(next.y, -next.x);
                    float along = 1f + Vector2.Dot(a, b);
                    var mitre = along > .25f ? (a + b) / along : (a + b).normalized * 2f;
                    into.Add(shape[k] + mitre * by);
                }
            }
        }
    }
}

using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    // R1185: the match HUD in the menus' look ("비스듬한 호두나무"): leaning plates of ebony, walnut, ivory and gold, letters with a dark
    // edge for what stands on the picture itself, and the notices. Everything is baked once at the pixel size it is drawn at and leans by
    // GUI.matrix, so the sides stay smooth. Sizes passed in are pixels; `s` is what one unit of the 1280 x 720 canvas is.
    public static partial class HudGlass
    {
        /// <summary>How far a plate's side leans for a pixel of its height, as the menus' plates.</summary>
        public const float Lean = SlantPlate.Lean;
        /// <summary>The lower ones lean, the taller ones stand straight.</summary>
        const float LeanMost = 66f;

        public static readonly Color Cream = Hex(0xF5DCAE), Soft = Hex(0xE2CBA4), Ink = Hex(0x2B180A), InkSoft = Hex(0x7A4F28), Ebony = Hex(0x2A180E),
            Amber = Hex(0xFFC03A), Late = Hex(0xFF8A6A);

        public enum Wood { Ebony, Walnut, Ivory, Gold, Red, Brown }

        static (Color top, Color low, Color side, Color light) Grain(Wood wood)
        {
            switch (wood)
            {
                case Wood.Walnut: return (Hex(0x7D4D29), Hex(0x5A351A), Hex(0x2A160A), new Color(1f, .86f, .62f, .5f));
                case Wood.Ivory: return (Hex(0xFFF3D6), Hex(0xECD09A), Hex(0x8D6A3C), Hex(0xFFFBF0));
                case Wood.Gold: return (Hex(0xFFD258), Hex(0xFFB02A), Hex(0x8A5206), Hex(0xFFEFB4));
                case Wood.Red: return (Hex(0xC0503A), Hex(0x8C2A1C), Hex(0x46100A), Hex(0xF09A80));
                case Wood.Brown: return (Hex(0xB47A42), Hex(0x8F5628), Hex(0x4A2A12), Hex(0xD8A468));
                default: return (new Color(58 / 255f, 34 / 255f, 19 / 255f, .95f), new Color(36 / 255f, 20 / 255f, 11 / 255f, .95f), Hex(0x140A05), new Color(1f, .8f, .5f, .16f));
            }
        }

        public static bool Leans(Rect r, float s) => r.height <= LeanMost * s;

        // ---------------------------------------------------------------- plates

        static readonly Dictionary<int, GUIStyle> sheets = new Dictionary<int, GUIStyle>();
        const int SheetsMost = 220;

        // A plate's own sheet for its height: a clear pixel all round (the sides' softness), a light line on top, the face's colours from
        // top to bottom, the thick side under it.
        static GUIStyle Sheet(Wood wood, int tall, int deep, int light)
        {
            int key = (int)wood | tall << 4 | deep << 16 | light << 24;
            if (sheets.TryGetValue(key, out var had) && had.normal.background != null) return had;
            if (sheets.Count >= SheetsMost)
            {
                foreach (var old in sheets.Values) if (old.normal.background != null) Object.Destroy(old.normal.background);
                sheets.Clear();
            }
            const int Wide = 12;
            var (top, low, side, line) = Grain(wood);
            var t = new Texture2D(Wide, tall + 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[Wide * (tall + 2)];
            int face = Mathf.Max(1, tall - deep);
            for (int y = 0; y < tall + 2; y++)
            {
                int down = tall - y;   // 0 the plate's top row, -1 the clear row over it, tall the one under
                var c = Color.Lerp(top, low, Mathf.Clamp01(down / (float)face));
                if (down >= 0 && down < light) c = Color.Lerp(c, new Color(line.r, line.g, line.b, c.a), line.a);
                if (down >= face) c = side;
                float there = down < 0 || down >= tall ? 0f : 1f;
                for (int x = 0; x < Wide; x++) px[y * Wide + x] = new Color(c.r, c.g, c.b, x == 0 || x == Wide - 1 ? 0f : c.a * there);
            }
            t.SetPixels(px);
            t.Apply(false, true);
            var made = new GUIStyle { border = new RectOffset(4, 4, 0, 0) };
            made.normal.background = t;
            return sheets[key] = made;
        }

        // Everything drawn until GUI.matrix is set back to what this returns leans about the rect's middle.
        static Matrix4x4 Tilt(Rect r, float lean)
        {
            var matrix = GUI.matrix;
            if (lean == 0f) return matrix;
            var skew = Matrix4x4.identity;
            skew.m01 = -lean;
            skew.m03 = lean * r.center.y;
            GUI.matrix = matrix * skew;
            return matrix;
        }

        static Rect Whole(Rect r)
        {
            float y = Mathf.Round(r.y), low = Mathf.Round(r.yMax);
            return new Rect(r.x, y, r.width, Mathf.Max(1f, low - y));
        }

        /// <summary>A plate of wood in the rect: <paramref name="deep"/> px of it are its thick side, at the bottom.</summary>
        public static void Plate(Rect r, Wood wood, float s, float deep = 0f, float alpha = 1f, float lean = Lean)
        {
            if (!Painting || r.width <= 1f || r.height <= 1f || alpha * GUI.color.a <= 0f) return;
            r = Whole(r);
            var style = Sheet(wood, (int)r.height, Mathf.RoundToInt(deep), Mathf.Max(1, Mathf.RoundToInt(1.1f * s)));
            var colour = GUI.color;
            var matrix = Tilt(r, lean);
            GUI.color = new Color(1f, 1f, 1f, alpha * colour.a);
            style.Draw(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), GUIContent.none, false, false, false, false);
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        /// <summary>A plate inside a line of one colour, <paramref name="wide"/> px, that runs round it on the outside.</summary>
        public static void Framed(Rect r, Wood wood, Color edge, float wide, float s, float deep = 0f, float lean = Lean)
        {
            r = Whole(r);
            wide = Mathf.Max(1f, Mathf.Round(wide));
            Slant(new Rect(r.x - wide, r.y - wide, r.width + 2f * wide, r.height + 2f * wide), lean, edge);
            Plate(r, wood, s, deep, 1f, lean);
        }

        /// <summary>The board of the notices and lists: low and leaning with a strip on its left, or tall and straight under an amber line.</summary>
        public static void Board(Rect r, float s, Color strip)
        {
            if (Leans(r, s))
            {
                Plate(r, Wood.Ebony, s);
                Slant(new Rect(r.x, r.y, 4f * s, r.height), Whole(r), Lean, strip);
                return;
            }
            Plate(r, Wood.Ebony, s, 0f, 1f, 0f);
            Round(new Rect(r.x, r.y, r.width, Mathf.Max(2f, Mathf.Round(2.6f * s))), strip == Cream ? Amber : strip, 0f);
        }

        /// <summary>A part of a leaning plate, leaning about the whole plate's middle.</summary>
        public static void Slant(Rect part, Rect of, float lean, Color c)
        {
            // Slant leans about the rect's own middle: moved by what the part's middle is off the plate's
            Slant(new Rect(part.x - lean * (part.center.y - of.center.y), part.y, part.width, part.height), lean, c);
        }

        static readonly Dictionary<int, GUIStyle> dusks = new Dictionary<int, GUIStyle>();

        /// <summary>A soft shadow of a rect, fading out over <paramref name="blur"/> px, <paramref name="down"/> px under it.</summary>
        public static void Dusk(Rect r, float blur, float down, float alpha, float lean = Lean) => Halo(r, blur, down, new Color(.08f, .03f, 0f, alpha), lean);

        /// <summary>The same softness in a colour: light round a plate.</summary>
        public static void Halo(Rect r, float blur, float down, Color c, float lean = Lean)
        {
            if (!Painting || c.a * GUI.color.a <= 0f) return;
            int b = Mathf.Clamp(Mathf.RoundToInt(blur), 2, 40);
            if (!dusks.TryGetValue(b, out var style) || style.normal.background == null)
            {
                int size = 4 * b + 4;
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = -BoxSdf(x + .5f, y + .5f, b, b, size - b, size - b, b * .4f);   // > 0 inside
                        float k = Mathf.Clamp01((d + b) / (2f * b));
                        px[y * size + x] = new Color(1f, 1f, 1f, k * k * (3f - 2f * k));
                    }
                t.SetPixels(px);
                t.Apply(false, true);
                style = new GUIStyle { border = new RectOffset(2 * b, 2 * b, 2 * b, 2 * b) };
                style.normal.background = t;
                dusks[b] = style;
            }
            var at = new Rect(r.x - b, r.y - b + down, r.width + 2f * b, r.height + 2f * b);
            var colour = GUI.color;
            var matrix = Tilt(r, lean);
            GUI.color = new Color(c.r, c.g, c.b, c.a * colour.a);
            style.Draw(at, GUIContent.none, false, false, false, false);
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        /// <summary>A square picture leaning by <paramref name="lean"/>, its two sides smoothed.</summary>
        public static void LeanPicture(Rect r, Texture picture, float lean, float bright = 1f, Color? edge = null, float wide = 2f)
        {
            if (!Painting || picture == null) return;
            r = Whole(r);
            var matrix = Tilt(r, lean);
            GUI.DrawTexture(r, picture, ScaleMode.StretchToFill, true, 0f, new Color(bright, bright, bright, GUI.color.a), 0f, 0f);
            GUI.matrix = matrix;
            // (a turned picture's sides are steps: a line over each)
            var line = edge ?? new Color(.17f, .09f, .04f, 1f);
            wide = Mathf.Max(2f, Mathf.Round(wide));
            Slant(new Rect(r.x - wide * .5f, r.y, wide, r.height), r, lean, line);
            Slant(new Rect(r.xMax - wide * .5f, r.y, wide, r.height), r, lean, line);
        }

        /// <summary>A leaning gauge: a dark rim round it, the filled share lighter along its top, a thin cut every <paramref name="cut"/> px.</summary>
        public static void Gauge(Rect r, float share, Color colour, float s, float cut = 0f, float lean = GaugeLean)
        {
            if (!Painting) return;
            r = Whole(r);
            float rim = Mathf.Max(1f, Mathf.Round(1.7f * s));
            Dusk(r, 5f * s, 2.5f * s, .4f, lean);
            Slant(new Rect(r.x - rim, r.y - rim, r.width + 2f * rim, r.height + 2f * rim), lean, Ebony);
            Slant(r, lean, Hex(0x5C3D26));
            share = Mathf.Clamp01(share);
            if (share > 0f)
            {
                var on = new Rect(r.x, r.y, r.width * share, r.height);
                Slant(on, r, lean, colour);
                Slant(new Rect(on.x, on.y + r.height * .55f, on.width, r.height * .45f), r, lean, new Color(.5f, .22f, 0f, .2f * colour.a));
                Slant(new Rect(on.x, on.y, on.width, Mathf.Max(1f, r.height * .16f)), r, lean, new Color(1f, 1f, 1f, .55f * colour.a));
            }
            if (cut <= 0f) return;
            float line = Mathf.Max(1f, 1.2f * s);
            for (float x = cut; x < r.width - line; x += cut) Slant(new Rect(r.x + x - line * .5f, r.y, line, r.height), r, lean, new Color(Ebony.r, Ebony.g, Ebony.b, .5f));
        }

        public const float GaugeLean = .287f;

        /// <summary>Two sentences of one text apart, for a notice's small line and its heading: at the first full stop or exclamation mark
        /// (or a wide gap) with more words after it. False: it is one.</summary>
        public static bool Split(string text, out string first, out string second)
        {
            first = text ?? "";
            second = "";
            for (int i = 0; i + 1 < first.Length; i++)
            {
                char c = first[i];
                bool full = c == '\u3002' || c == '\uff01', stop = (c == '.' || c == '!') && first[i + 1] == ' ', gap = c == ' ' && first[i + 1] == ' ';
                if (!full && !stop && !gap) continue;
                string rest = first.Substring(i + 1).Trim();
                if (rest.Length == 0) return false;
                first = c == '!' || c == '\uff01' ? first.Substring(0, i + 1) : first.Substring(0, i).TrimEnd();
                second = rest;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- letters and pictures on the game's own picture

        /// <summary>Words with a dark edge all round, <paramref name="edge"/> px wide: for what stands on the picture with no plate.</summary>
        public static void Edged(Rect r, string text, Font font, float size, Color colour, TextAnchor anchor, float edge, bool bold = false)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            var style = Style(font, size, anchor, bold);
            var old = GUI.color;
            GUI.color = Lettered(Ebony, colour.a * old.a);
            int ways = edge > 2.4f ? 16 : 8;
            for (int i = 0; i < ways; i++)
            {
                float a = i * Mathf.PI * 2f / ways;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * edge, r.y + Mathf.Sin(a) * edge, r.width, r.height), text, style);
            }
            GUI.Label(new Rect(r.x, r.y + edge * 1.7f, r.width, r.height), text, style);
            GUI.color = Lettered(colour, colour.a * old.a);
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        /// <summary>How far a font's baseline is under the top of its line.</summary>
        public static float Ascent(Font font, float size) => font == null || font.fontSize <= 0 ? size * .9f : font.ascent * Mathf.Max(1, Mathf.RoundToInt(size)) / (float)font.fontSize;

        /// <summary>A piece's icon with a soft drop under it. <paramref name="alpha"/> dims one who is out.</summary>
        public static void Piece(Rect r, PieceKind kind, int team, float s, float alpha = 1f)
        {
            var icon = ChessIcon(kind, team);
            Image(new Rect(r.x, r.y + 1.2f * s, r.width, r.height), icon, 0f, .5f * alpha);
            Image(r, icon, 1f, alpha);
        }

        /// <summary>The colour of the board's square a team's piece stands out on: a light one under black, a brown one under white.</summary>
        public static Color Square(int team) => team == 1 ? Hex(0xE6C48C) : Hex(0x70452A);

        /// <summary>A piece on its square of the board, leaning as the plate it stands on.</summary>
        public static void OnSquare(Rect r, PieceKind kind, int team, float s, float alpha = 1f)
        {
            Slant(r, Lean, Alpha(Square(team), alpha));
            float tall = Mathf.Min(r.height * .8f, r.width * .92f), wide = tall * .8f;
            Piece(new Rect(r.center.x - wide * .5f, r.center.y - tall * .5f, wide, tall), kind, team, s, alpha);
        }

        // ---------------------------------------------------------------- marks

        public enum Mark { Check, Flag, Eagle, Eye, Board, Sword, Alert, Clock, Fist }

        /// <summary>A line drawing in one colour, in a square.</summary>
        public static void Sign(Rect r, Mark mark, Color colour)
        {
            if (!Painting) return;
            float side = Mathf.Min(r.width, r.height);
            var t = Bake("mark" + (int)mark, side, 24f, 24f, (u, v, aa) => MarkPixel(mark, u, v, aa));
            var c = new Color(colour.r, colour.g, colour.b, colour.a * GUI.color.a);
            GUI.DrawTexture(new Rect(r.center.x - side * .5f, r.center.y - side * .5f, side, side), t, ScaleMode.StretchToFill, true, 0f, c, 0f, 0f);
        }

        static float Lines(float u, float v, params float[] at)
        {
            float d = 99f;
            for (int i = 0; i + 3 < at.Length; i += 2) d = Mathf.Min(d, SegSdf(u, v, at[i], at[i + 1], at[i + 2], at[i + 3]));
            return d;
        }

        static Color MarkPixel(Mark mark, float u, float v, float aa)
        {
            float d, wide = 1.25f;
            switch (mark)
            {
                case Mark.Check: d = Lines(u, v, 4.5f, 12.5f, 10f, 18f, 20f, 6.5f); wide = 1.7f; break;
                case Mark.Flag: d = Mathf.Min(Lines(u, v, 5.5f, 21.5f, 5.5f, 3f, 18.5f, 3f, 15.5f, 8f, 18.5f, 13f, 5.5f, 13f), 99f); break;
                case Mark.Eagle: d = Mathf.Min(Lines(u, v, 1.5f, 7f, 7f, 6f, 12f, 12f, 17f, 6f, 22.5f, 7f), Lines(u, v, 2f, 11f, 7f, 11.5f, 12f, 19f, 17f, 11.5f, 22f, 11f)); break;
                case Mark.Eye:
                    float lid = Mathf.Abs(new Vector2(u - 12f, v < 12f ? v - 18.6f : v - 5.4f).magnitude - 12.6f);
                    d = u > 1.4f && u < 22.6f && Mathf.Abs(v - 12f) < 6.4f ? lid : 99f;
                    d = Mathf.Min(d, Mathf.Max(0f, new Vector2(u - 12f, v - 12f).magnitude - 2.2f));
                    break;
                case Mark.Board:
                {
                    // two dark squares of four, inside a frame
                    float frame = Mathf.Abs(BoxSdf(u, v, 3.5f, 3.5f, 20.5f, 20.5f, 1.5f)) - 1.1f;
                    float squares = Mathf.Min(BoxSdf(u, v, 3.5f, 3.5f, 12f, 12f, 0f), BoxSdf(u, v, 12f, 12f, 20.5f, 20.5f, 0f));
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - Mathf.Min(frame, squares) / aa));
                }
                case Mark.Sword: d = Mathf.Min(Lines(u, v, 20.5f, 3.5f, 8.5f, 15.5f), Lines(u, v, 5.5f, 12.5f, 11.5f, 18.5f), Lines(u, v, 8f, 16f, 3.8f, 20.2f)); wide = 1.5f; break;
                case Mark.Alert: d = Mathf.Min(Lines(u, v, 12f, 4f, 12f, 14f), Mathf.Max(0f, new Vector2(u - 12f, v - 19.4f).magnitude - .5f)); wide = 1.8f; break;
                case Mark.Clock: d = Mathf.Min(Mathf.Abs(new Vector2(u - 12f, v - 12f).magnitude - 9f), Lines(u, v, 12f, 6.8f, 12f, 12f, 16f, 14f)); break;
                default: d = Mathf.Min(Mathf.Abs(BoxSdf(u, v, 5f, 7f, 19f, 19f, 4f)), Lines(u, v, 9.7f, 7f, 9.7f, 12.5f), Lines(u, v, 14.3f, 7f, 14.3f, 12.5f)); break;
            }
            return new Color(1f, 1f, 1f, Mathf.Clamp01(.5f - (d - wide) / aa));
        }

        const int RingSteps = 48;

        /// <summary>A ring that fills clockwise from the top with <paramref name="share"/> of it amber, the rest dark.</summary>
        public static void Ring(Rect r, float share)
        {
            if (!Painting) return;
            int step = Mathf.Clamp(Mathf.RoundToInt(share * RingSteps), 0, RingSteps);
            var t = Bake("ring" + step + "_", r.height, 32f, 32f, (u, v, aa) =>
            {
                float x = u - 16f, y = v - 16f, far = Mathf.Sqrt(x * x + y * y), turn = Mathf.Atan2(x, -y) / (2f * Mathf.PI);
                if (turn < 0f) turn += 1f;
                float cover = Mathf.Clamp01(.5f - (Mathf.Abs(far - 13.6f) - 2f) / aa);
                float soft = aa / (2f * Mathf.PI * 13.6f), on = Mathf.Clamp01((step / (float)RingSteps - turn) / soft + .5f);
                if (step == RingSteps) on = 1f;
                var c = Color.Lerp(new Color(0f, 0f, 0f, .5f), Amber, on);
                c.a *= cover;
                return c;
            });
            Image(r, t, 1f, 1f, 0f, ScaleMode.StretchToFill);
        }

        // ---------------------------------------------------------------- the notices

        /// <summary>What a notice says: a mark or a piece in its tile, a heading, a smaller line, and what stands at its right end.</summary>
        public struct Said
        {
            public Mark? Mark;
            public bool Crowned;                    // the crown in the tile
            public PieceKind? Face;                 // a piece in the tile, with the ring round it
            public int Team;
            public float Ring;                      // 0..1 of the ring (Face only)
            public string Badge;                    // letters in the tile ("+1")
            public string Title, Line, Right;
            public bool Bright;                     // ivory with dark letters
            public int Pips, Of;                    // small pieces at the right end, so many of them there
            public float Time;                      // 0..1: an amber line along the bottom; 0 none
            public Color? Strip;                    // the left side's colour; ivory without
        }

        /// <summary>How big a notice is, in px. <paramref name="room"/> is the widest it may be.</summary>
        public static Vector2 NoticeSize(in Said n, float s, float room) => Notice(n, default, s, room, false);

        /// <summary>A notice in the rect that <see cref="NoticeSize"/> gave the size of.</summary>
        public static void Notice(in Said n, Rect at, float s, float room) => Notice(n, at, s, room, true);

        static Vector2 Notice(in Said n, Rect at, float s, float room, bool draw)
        {
            bool tile = n.Mark != null || n.Crowned || n.Face != null || n.Badge != null, two = !string.IsNullOrEmpty(n.Line);
            float tall = two ? 47f * s : 35f * s, pad = (tile ? 12f : 20f) * s, tileWide = !tile ? 0f : n.Badge != null ? Mathf.Max(tall, Width(n.Badge, Display(n.Badge), 25f * s) + 22f * s) : (two ? 36f : 27f) * s;
            float gap = tile ? 11f * s : 0f, end = 20f * s;
            var titleFace = Display(n.Title);
            float titleSize = (two ? 16.5f : 17f) * s, lineSize = 10.6f * s;
            float rightWide = !string.IsNullOrEmpty(n.Right) ? Width(n.Right, Display(n.Right), 23f * s) + 14f * s : n.Of > 0 ? n.Of * 17f * s + 10f * s : 0f;
            float most = room - pad - tileWide - gap - rightWide - end;
            float titleWide = Width(n.Title, titleFace, titleSize);
            if (titleWide > most)
            {
                titleSize = Mathf.Max(9f * s, Mathf.Floor(titleSize * most / titleWide));
                titleWide = Width(n.Title, titleFace, titleSize);
            }
            List<string> rows = null;
            float lineWide = 0f;
            if (two)
            {
                rows = HudRows.Words(n.Line, Mathf.Max(most, titleWide), ref lineSize, out lineWide, true);
                tall += (rows.Count - 1) * lineSize * 1.3f;
            }
            float words = Mathf.Max(titleWide, lineWide), wide = pad + tileWide + gap + words + rightWide + end;
            if (!draw) return new Vector2(wide, tall);

            Dusk(at, 9f * s, 4f * s, .5f);
            Plate(at, n.Bright ? Wood.Ivory : Wood.Ebony, s);
            var strip = n.Strip ?? (n.Bright ? Amber : Cream);
            var whole = Whole(at);
            float x = at.x + pad;
            if (n.Badge != null)
            {
                // the badge takes the plate's whole left end
                var end0 = new Rect(at.x, at.y, tileWide, at.height);
                Plate(end0, Wood.Gold, s);
                Text(end0, n.Badge, Display(n.Badge), 25f * s, Ink);
                x = at.x + tileWide;
            }
            else
            {
                Slant(new Rect(whole.x, whole.y, 5f * s, whole.height), whole, Lean, strip);
                if (tile)
                {
                    float side = tileWide;
                    var box = new Rect(x, at.center.y - side * .5f, side, side);
                    if (n.Face != null)
                    {
                        Disc(box.center.x, box.center.y, side * .37f, Square(n.Team));
                        Ring(new Rect(box.x - 2f * s, box.y - 2f * s, side + 4f * s, side + 4f * s), n.Ring);
                        Piece(new Rect(box.x + side * .22f, box.y + side * .2f, side * .56f, side * .6f), n.Face.Value, n.Team, s);
                    }
                    else
                    {
                        if (!n.Bright) Plate(box, Wood.Ivory, s);
                        if (n.Crowned) Image(new Rect(box.x + side * .2f, box.y + side * .24f, side * .6f, side * .51f), Crown(side * .51f), 1f, 1f, 0f, ScaleMode.StretchToFill);
                        else Sign(new Rect(box.x + side * .17f, box.y + side * .17f, side * .66f, side * .66f), n.Mark.Value, Ink);
                    }
                }
                x += tileWide;
            }
            x += gap;
            var ink = n.Bright ? Ink : Color.white;
            if (two)
            {
                float lines = rows.Count * lineSize * 1.3f, high = titleSize * 1.18f, y = at.center.y - (high + lines) * .5f - 1f * s;
                Text(new Rect(x, y, words + 4f, high), n.Title, titleFace, titleSize, ink, TextAnchor.MiddleLeft);
                y += high + 1f * s;
                foreach (var row in rows)
                {
                    Text(new Rect(x, y, words + 4f, lineSize * 1.3f), row, Body, lineSize, n.Bright ? InkSoft : Soft, TextAnchor.MiddleLeft, true);
                    y += lineSize * 1.3f;
                }
            }
            else Text(new Rect(x, at.y, words + 4f, at.height), n.Title, titleFace, titleSize, ink, TextAnchor.MiddleLeft);
            float right = at.xMax - end;
            if (!string.IsNullOrEmpty(n.Right)) Text(new Rect(right - rightWide, at.y, rightWide, at.height), n.Right, Display(n.Right), 23f * s, n.Bright ? InkSoft : Amber, TextAnchor.MiddleRight);
            else if (n.Of > 0)
            {
                // on a strip of the squares' colour where the plate is as dark as they are
                if (n.Team == 1 && !n.Bright) Slant(new Rect(right - n.Of * 17f * s - 4f * s, at.center.y - 11.5f * s, n.Of * 17f * s + 7f * s, 23f * s), Lean, Square(1));
                for (int i = 0; i < n.Of; i++)
                    Piece(new Rect(right - (n.Of - i) * 17f * s, at.center.y - 9.5f * s, 16f * s, 19f * s), PieceKind.Pawn, n.Team, s, i < n.Pips ? 1f : .28f);
            }
            if (n.Time > 0f)
            {
                float thick = Mathf.Max(2f, Mathf.Round(2.6f * s));
                Slant(new Rect(whole.x, whole.yMax - thick, whole.width * Mathf.Clamp01(n.Time), thick), whole, Lean, Amber);
            }
            return new Vector2(wide, tall);
        }
    }
}

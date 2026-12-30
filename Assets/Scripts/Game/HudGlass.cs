using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1010 (user 12-05, the Pawn Rush HUD canvas "A안 3차" https://claude.ai/artifact/MA4pUQkbvPq3RREdwJkpAz: "유니티에
    /// 넣어줘"): the lobby's look for the IMGUI match HUD - smoked glass inside a thin gold line (NetworkHud.uss design A),
    /// gold kickers, the title face for numbers and titles, the lobby's chess icons, a drawn mouse and keyboard keys. Shared
    /// by the Pawn Rush standings, skill bar, stamina bar, grab cue and mini-game card. Everything is laid out on the
    /// canvas's 1280 x 720 and scaled by the screen's height (<see cref="Scale"/>); sizes passed in are pixels already
    /// scaled.
    /// R1185 (the user 12-28, the look "비스듬한 호두나무" for the whole game): the glass gave way to the menus' walnut. A low box is a
    /// leaning ebony plate with an ivory strip on its left, a tall one stands straight under an amber line; what is this player's is
    /// gold or ivory. The plates themselves, the edged letters, the marks and the notices are in HudGlass.Wood.cs.
    /// </summary>
    public static partial class HudGlass
    {
        public static readonly Color Glass = new Color(42 / 255f, 24 / 255f, 14 / 255f, .94f),
            Line = new Color(245 / 255f, 220 / 255f, 174 / 255f, .5f),
            Kick = Hex(0xFFCE4E), Gold = Hex(0xFFC03A), GoldText = Hex(0xFFE09A), Ivory = Hex(0xFFF3E2),
            Dark = Hex(0x2B180A), Ours = Hex(0x74D4FF), Theirs = Hex(0xFF7C86);

        /// <summary>The canvas is 1280 x 720: the HUD scales with the screen's height.</summary>
        public static float Scale => Mathf.Clamp(Screen.height / 720f, .7f, 2.4f);

        public static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        public static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static bool Painting => Event.current != null && Event.current.type == EventType.Repaint;

        // ---------------------------------------------------------------- shapes

        /// <summary>A rounded rectangle, filled (line 0) or only its edge, <paramref name="line"/> px wide inside the rect.
        /// Under GUI.color's alpha, so a fading group fades whole.</summary>
        public static void Round(Rect r, Color c, float radius, float line = 0f)
        {
            if (!Painting || r.width <= 0f || r.height <= 0f) return;
            c.a *= GUI.color.a;
            if (c.a <= 0f) return;
            radius = Mathf.Max(0f, Mathf.Min(radius, Mathf.Min(r.width, r.height) * .5f));
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, line, radius);
        }

        /// <summary>A disc of <paramref name="radius"/> px about a point.</summary>
        public static void Disc(float x, float y, float radius, Color c) =>
            Round(new Rect(x - radius, y - radius, radius * 2f, radius * 2f), c, radius);

        /// <summary>The match HUD's board: a low one a leaning ebony plate with an ivory strip on its left, a tall one straight under an
        /// amber line (R1185; the smoked glass inside a gold line before).</summary>
        public static void Box(Rect r, float s) => Board(r, s, Cream);

        public static void Box(Rect r, float s, Color glass, Color line, float radius = 4f)
        {
            float w = Mathf.Max(1f, s);
            Round(r, line, radius * s, w);
            Round(new Rect(r.x + w, r.y + w, r.width - 2f * w, r.height - 2f * w), glass, Mathf.Max(0f, radius * s - w));
        }

        /// <summary>The soft shadow under a <see cref="Box(Rect, float)"/> of the same rect, leaning as it does.</summary>
        public static void Shadow(Rect r, float s, float blur = 8f, float down = 4f, float alpha = .45f) =>
            Dusk(r, blur * s, down * s, alpha, Leans(r, s) ? Lean : 0f);

        static GUIStyle sheet;
        static readonly Texture2D[] threads = new Texture2D[8];

        /// <summary>R1160: a leaning sheet (the promotion cards, as the cards of Sword Fight's piece pick): the rect with its top
        /// moved right and its bottom left by <paramref name="lean"/> of the height between them. Its sides are soft by a pixel.</summary>
        public static void Slant(Rect r, float lean, Color c)
        {
            if (!Painting || r.width <= 0f || r.height <= 0f || c.a * GUI.color.a <= 0f) return;
            if (sheet == null || sheet.normal.background == null)
            {
                var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var px = new Color[256];
                for (int i = 0; i < px.Length; i++)
                    px[i] = new Color(1f, 1f, 1f, i % 16 == 0 || i % 16 == 15 || i < 16 || i >= 240 ? 0f : 1f);
                t.SetPixels(px);
                t.Apply(false, true);
                sheet = new GUIStyle { border = new RectOffset(4, 4, 4, 4) };
                sheet.normal.background = t;
            }
            var colour = GUI.color;
            var matrix = GUI.matrix;
            var skew = Matrix4x4.identity;
            skew.m01 = -lean;
            skew.m03 = lean * r.center.y;
            GUI.matrix = matrix * skew;
            GUI.color = new Color(c.r, c.g, c.b, c.a * colour.a);
            // R1185: a line thinner than the sheet's own borders came out in steps: a picture of just its width, clear at both sides
            if (r.width < 7f) GUI.DrawTexture(new Rect(r.x - 1f, r.y, r.width + 2f, r.height), Thread(Mathf.Max(1, Mathf.RoundToInt(r.width))));
            else sheet.Draw(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), GUIContent.none, false, false, false, false);
            GUI.matrix = matrix;
            GUI.color = colour;
        }

        static Texture2D Thread(int wide)
        {
            var t = threads[wide];
            if (t != null) return t;
            t = new Texture2D(wide + 2, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < wide + 2; x++) t.SetPixel(x, 0, new Color(1f, 1f, 1f, x == 0 || x == wide + 1 ? 0f : 1f));
            t.Apply(false, true);
            return threads[wide] = t;
        }

        /// <summary>The point is on the sheet <see cref="Slant"/> draws.</summary>
        public static bool OnSlant(Rect r, float lean, Vector2 at) =>
            at.y >= r.y && at.y <= r.yMax && at.x - lean * (r.center.y - at.y) >= r.x && at.x - lean * (r.center.y - at.y) <= r.xMax;

        /// <summary>A rounded pill (the "나" and "우리 팀" tags).</summary>
        public static void Pill(Rect r, Color fill) => Round(r, fill, r.height * .5f);

        // ---------------------------------------------------------------- text

        static GUIStyle words;
        static readonly GUIContent content = new GUIContent();

        /// <summary>The body font of the language shown.</summary>
        public static Font Body => RuntimePanels.BodyFont;

        /// <summary>The title face that has every letter of <paramref name="text"/>, else the body font.</summary>
        public static Font Display(string text)
        {
            var face = RuntimePanels.DisplayFaceFor(text);
            return face != null ? face : RuntimePanels.BodyFont;
        }

        public static GUIStyle Style(Font font, float size, TextAnchor anchor, bool bold)
        {
            if (words == null)
            {
                words = new GUIStyle { richText = false, wordWrap = false, clipping = TextClipping.Overflow };
                words.normal.textColor = Color.white;
            }
            words.font = font;
            words.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            words.alignment = anchor;
            // a title face has one weight; a fake bold on it smears
            words.fontStyle = bold && !RuntimePanels.IsDisplay(font) ? FontStyle.Bold : FontStyle.Normal;
            return words;
        }

        public static float Width(string text, Font font, float size, bool bold = false)
        {
            content.text = text ?? "";
            return Style(font, size, TextAnchor.MiddleLeft, bold).CalcSize(content).x;
        }

        /// <summary>Text in the rect, with a drop <paramref name="shadow"/> px under it (the canvas's text-shadow) when
        /// it is above 0, or with a dark edge all round when <paramref name="edge"/>.</summary>
        public static void Text(Rect r, string text, Font font, float size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter,
                                bool bold = false, float shadow = 0f, bool edge = false)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            var style = Style(font, size, anchor, bold);
            var old = GUI.color;
            var dark = new Color(0f, 0f, 0f, .85f * colour.a * old.a);
            if (edge)
            {
                float e = Mathf.Max(1f, size / 18f);
                GUI.color = dark;
                GUI.Label(new Rect(r.x - e, r.y, r.width, r.height), text, style);
                GUI.Label(new Rect(r.x + e, r.y, r.width, r.height), text, style);
                GUI.Label(new Rect(r.x, r.y - e, r.width, r.height), text, style);
                GUI.Label(new Rect(r.x, r.y + e, r.width, r.height), text, style);
            }
            if (shadow > 0f)
            {
                GUI.color = dark;
                GUI.Label(new Rect(r.x, r.y + shadow, r.width, r.height), text, style);
            }
            GUI.color = Lettered(colour, colour.a * old.a);
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        /// <summary>R1185: in a build OnGUI's letters come out darker than the colour asked for (the project's linear colour space), its plates
        /// and pictures do not: the colour that shows as <paramref name="c"/>. The Editor's Game view shows letters as they were asked for
        /// (both measured on 2026-12-28: a build's 217, 174, 98 came out as 167, 103, 34; the Editor gave back just what it was given).</summary>
        public static Color Lettered(Color c, float alpha)
        {
            if (QualitySettings.activeColorSpace == ColorSpace.Linear && !Application.isEditor) c = c.gamma;
            c.a = alpha;
            return c;
        }

        /// <summary>A gold kicker: small bold letters set <paramref name="spacing"/> px apart (the canvas's letter-spacing),
        /// placed in the rect by <paramref name="anchor"/>'s left, centre or right.</summary>
        public static void Kicker(Rect r, string text, float size, Color colour, float spacing, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            var font = Body;
            float total = 0f;
            for (int i = 0; i < text.Length; i++) total += Width(text[i].ToString(), font, size, true) + (i > 0 ? spacing : 0f);
            float x = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter || anchor == TextAnchor.LowerCenter ? r.center.x - total * .5f
                    : anchor == TextAnchor.MiddleRight || anchor == TextAnchor.UpperRight || anchor == TextAnchor.LowerRight ? r.xMax - total : r.x;
            for (int i = 0; i < text.Length; i++)
            {
                string c = text[i].ToString();
                float w = Width(c, font, size, true);
                Text(new Rect(x, r.y, w + 2f, r.height), c, font, size, colour, TextAnchor.MiddleLeft, true);
                x += w + spacing;
            }
        }

        /// <summary>R1160: black leaning words, as the lobby's and the piece pick's titles (R1204: the title face, which leans itself).</summary>
        public static void Italic(Rect r, string text, float size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, float shadow = 0f)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            var face = RuntimePanels.DisplayFaceFor(text);
            var style = Style(face != null ? face : Body, size, anchor, true);
            if (face == null) style.fontStyle = FontStyle.BoldAndItalic;
            var old = GUI.color;
            if (shadow > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, .7f * colour.a * old.a);
                GUI.Label(new Rect(r.x, r.y + shadow, r.width, r.height), text, style);
            }
            GUI.color = Lettered(colour, colour.a * old.a);
            GUI.Label(r, text, style);
            GUI.color = old;
        }

        /// <summary>A text cut with "…" to the room it has, in px.</summary>
        public static string Fit(string text, float room, float size, bool bold = true)
        {
            if (string.IsNullOrEmpty(text) || Width(text, Body, size, bold) <= room) return text ?? "";
            for (int n = text.Length - 1; n > 1; n--)
            {
                string cut = text.Substring(0, n).TrimEnd() + "…";
                if (Width(cut, Body, size, bold) <= room) return cut;
            }
            return text.Substring(0, 1) + "…";
        }

        /// <summary>R1160: a text broken into rows of <paramref name="room"/> px between its words (the text engine breaks Korean
        /// inside a word), a word too long for a row by its letters (Chinese has no spaces).</summary>
        public static List<string> Rows(string text, float room, float size, bool bold = true)
        {
            var rows = new List<string>();
            string row = "";
            foreach (string word in (text ?? "").Split(' '))
            {
                string next = row.Length > 0 ? row + " " + word : word;
                if (Width(next, Body, size, bold) <= room) { row = next; continue; }
                if (row.Length > 0) rows.Add(row);
                row = word;
                while (row.Length > 1 && Width(row, Body, size, bold) > room)
                {
                    int n = row.Length - 1;
                    while (n > 1 && Width(row.Substring(0, n), Body, size, bold) > room) n--;
                    rows.Add(row.Substring(0, n));
                    row = row.Substring(n);
                }
            }
            if (row.Length > 0) rows.Add(row);
            return rows;
        }

        // ---------------------------------------------------------------- pictures

        static readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>();

        /// <summary>The lobby's chess icons (Resources/Loading/ChessIcons, the entrance screen's); null when missing.</summary>
        public static Texture2D ChessIcon(PieceKind kind, int team)
        {
            int key = (int)kind * 2 + (team == 1 ? 1 : 0);
            if (icons.TryGetValue(key, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Loading/ChessIcons/" + kind + (team == 1 ? "_Black" : "_White"));
            icons[key] = t;
            return t;
        }

        /// <summary>A picture in the rect, darkened by <paramref name="brightness"/>, rounded by <paramref name="radius"/>.</summary>
        public static void Image(Rect r, Texture tex, float brightness = 1f, float alpha = 1f, float radius = 0f, ScaleMode mode = ScaleMode.ScaleToFit)
        {
            if (!Painting || tex == null) return;
            var c = new Color(brightness, brightness, brightness, alpha * GUI.color.a);
            GUI.DrawTexture(r, tex, mode, true, 0f, c, 0f, radius);
        }

        /// <summary>A keyboard key, drawn: ivory with a dark rim and a darker foot (R1185; dark with a light edge before).</summary>
        public static void KeyCap(Rect r, string key, float s, float size = 11f)
        {
            Round(r, Hex(0x2A180E), 4f * s);
            var body = new Rect(r.x + 1.6f * s, r.y + 1.6f * s, r.width - 3.2f * s, r.height - 3.2f * s);
            Round(body, Hex(0xC79A5E), 2.6f * s);
            var face = new Rect(body.x, body.y, body.width, body.height - 2.4f * s);
            Round(face, Hex(0xFFF6E2), 2.6f * s);
            Text(face, key, Body, size * s, Dark, TextAnchor.MiddleCenter, true);
        }

        static readonly Dictionary<string, Texture2D> baked = new Dictionary<string, Texture2D>();

        /// <summary>The controls' mouse (the canvas's 18 x 26 drawing), its left or right button lit gold, baked at
        /// <paramref name="height"/> px.</summary>
        public static Texture2D Mouse(bool right, float height) => Bake("mouse" + right, height, 18f, 26f, (u, v, aa) => MousePixel(u, v, aa, 0f, right, true, false));

        /// <summary>R1160: a gold arrow head to the left or the right (the spectators' row), of the canvas's 9 x 14.</summary>
        public static Texture2D Arrow(bool right, float height) => Bake("arrow" + right, height, 9f, 14f, (u, v, aa) =>
        {
            float x = right ? 9f - u : u;
            float d = Mathf.Min(SegSdf(x, v, 7.5f, 1.5f, 1.5f, 7f), SegSdf(x, v, 1.5f, 7f, 7.5f, 12.5f));
            var c = Gold;
            c.a = Mathf.Clamp01((1.2f - d) / aa + .5f);
            return c;
        });

        /// <summary>The mouse with a button held down: two short gold strokes pressing onto it from above (18 x 34).</summary>
        public static Texture2D HoldMouse(bool right, float height) => Bake("hold" + right, height, 18f, 34f, (u, v, aa) =>
        {
            v -= 8f;
            var c = MousePixel(u, v, aa, 0f, right, true, false);
            for (int m = -1; m <= 1; m += 2)
            {
                float x = (right ? 13.5f : 4.5f) + m * 2.2f;
                c = Over(c, Gold, (.5f * aa - (SegSdf(u, v, x, -1.2f, x + m * 1.1f, -6.2f) - .8f)) / aa);
            }
            return c;
        });

        /// <summary>R1227: the mouse with its wheel lit and an arrow up and one down beside it: turn it (32 x 26, the mouse its left 18).</summary>
        public static Texture2D WheelMouse(float height) => Bake("wheel", height, 32f, 26f, (u, v, aa) =>
        {
            var c = MousePixel(u, v, aa, 0f, false, false, false, true);
            float wheel = BoxSdf(u, v, 6.6f, 3.2f, 11.4f, 10.2f, 2.4f);
            c = Over(c, Dark, (.5f * aa - (wheel - .5f)) / aa);
            c = Over(c, Gold, (.5f * aa - (wheel + .4f)) / aa);
            float d = Mathf.Min(Mathf.Min(SegSdf(u, v, 22.6f, 10f, 26f, 5.5f), SegSdf(u, v, 26f, 5.5f, 29.4f, 10f)),
                                Mathf.Min(SegSdf(u, v, 22.6f, 16f, 26f, 20.5f), SegSdf(u, v, 26f, 20.5f, 29.4f, 16f)));
            c = Over(c, Hex(0x2A180E), (.5f * aa - (d - 2f)) / aa);
            return Over(c, Gold, (.5f * aa - (d - 1f)) / aa);
        });

        /// <summary>The grab cue's mouse (the canvas's 30 x 28 drawing): the left button lit gold and two tick marks either
        /// side, the clicks.</summary>
        public static Texture2D MashMouse(float height) => Bake("mash", height, 30f, 28f, (u, v, aa) => MousePixel(u, v, aa, 6f, false, false, true));

        /// <summary>The crown platform's mark (the canvas's 20 x 17 crown).</summary>
        public static Texture2D Crown(float height) => Bake("crown", height, 20f, 17f, CrownPixel);

        delegate Color Pixel(float u, float v, float aa);

        static Texture2D Bake(string name, float height, float viewW, float viewH, Pixel pixel)
        {
            int h = Mathf.Max(4, Mathf.RoundToInt(height));
            string key = name + h;
            if (baked.TryGetValue(key, out var t) && t != null) return t;
            float k = h / viewH;
            int w = Mathf.Max(4, Mathf.RoundToInt(viewW * k));
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = pixel((x + .5f) / k, (h - y - .5f) / k, 1f / k);
            t.SetPixels(px);
            t.Apply(false, true);
            baked[key] = t;
            return t;
        }

        static float BoxSdf(float px, float py, float x0, float y0, float x1, float y1, float r)
        {
            float qx = Mathf.Abs(px - (x0 + x1) / 2f) - ((x1 - x0) / 2f - r), qy = Mathf.Abs(py - (y0 + y1) / 2f) - ((y1 - y0) / 2f - r);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float SegSdf(float px, float py, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(px - ax, py - ay);
            var b = new Vector2(bx - ax, by - ay);
            float t = Mathf.Clamp01(Vector2.Dot(p, b) / b.sqrMagnitude);
            return (p - b * t).magnitude;
        }

        static Color Over(Color under, Color over, float cover)
        {
            float a = over.a * Mathf.Clamp01(cover);
            float outA = a + under.a * (1f - a);
            if (outA <= 0f) return Color.clear;
            var c = (over * a + under * under.a * (1f - a)) / outA;
            c.a = outA;
            return c;
        }

        // u, v in the drawing's units (v down); the body is 16 x 24 from (ox + 1, 1), radius 8.
        static Color MousePixel(float u, float v, float aa, float ox, bool right, bool wheel, bool ticks, bool plain = false)
        {
            var line = new Color(255 / 255f, 243 / 255f, 226 / 255f, ticks ? .95f : .9f);
            float mid = ox + 9f;
            float body = BoxSdf(u, v, ox + 1f, 1f, ox + 17f, 25f, 8f);
            Color fill = ticks ? Hex(0x3A2415) : Color.Lerp(Hex(0x5A3A22), Hex(0x2A180E), v / 26f);
            Color c = Over(Color.clear, fill, (.5f * aa - body) / aa);
            float inside = BoxSdf(u, v, ox + 1.5f, 1.5f, ox + 16.5f, 24.5f, 7.5f);
            bool lit = !plain && v < 11f && (right ? u > mid : u < mid);
            if (lit) c = Over(c, Gold, Mathf.Min((.5f * aa - inside) / aa, (right ? u - mid : mid - u) / aa + .5f, (11f - v) / aa + .5f));
            float seam = Mathf.Min(v <= 11f ? Mathf.Abs(u - mid) : 99f, Mathf.Abs(v - 11f));
            if (inside < 0f) c = Over(c, line, (.5f - seam) / aa + .5f);
            if (wheel) c = Over(c, Dark, (.5f * aa - BoxSdf(u, v, mid - 1f, 4f, mid + 1f, 8f, 1f)) / aa);
            c = Over(c, line, (.5f - Mathf.Abs(body)) / aa + .5f);
            if (ticks)
            {
                float d = Mathf.Min(Mathf.Min(SegSdf(u, v, 4f, 3f, 1.5f, .8f), SegSdf(u, v, 3.5f, 7.5f, .5f, 7.5f)),
                                    Mathf.Min(SegSdf(u, v, 26f, 3f, 28.5f, .8f), SegSdf(u, v, 26.5f, 7.5f, 29.5f, 7.5f)));
                c = Over(c, Gold, (.75f - d) / aa + .5f);
            }
            return c;
        }

        // The canvas's crown: the five-point outline and the band under it, gold with a thin dark edge.
        static readonly Vector2[] CrownShape = { new Vector2(2f, 12f), new Vector2(1f, 3f), new Vector2(6f, 7.5f), new Vector2(10f, 1.5f),
                                                  new Vector2(14f, 7.5f), new Vector2(19f, 3f), new Vector2(18f, 12f) };

        static Color CrownPixel(float u, float v, float aa)
        {
            // the outline's signed distance: the nearest edge, negative inside
            float d = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = CrownShape.Length - 1; i < CrownShape.Length; j = i++)
            {
                Vector2 a = CrownShape[i], b = CrownShape[j];
                d = Mathf.Min(d, SegSdf(u, v, a.x, a.y, b.x, b.y));
                if ((a.y > v) != (b.y > v) && u < (b.x - a.x) * (v - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            if (inside) d = -d;
            var edge = Hex(0x2A180E);
            Color c = Over(Color.clear, edge, (.5f * aa - (d - .5f)) / aa);
            c = Over(c, Gold, (.5f * aa - d) / aa);
            float band = BoxSdf(u, v, 2f, 13.5f, 18f, 16f, 1f);
            c = Over(c, Gold, (.5f * aa - band) / aa);
            return c;
        }
    }
}

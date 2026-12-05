using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.Game
{
    /// <summary>
    /// R1010 (user 12-05, the Pawn Rush HUD canvas "A안 3차" https://claude.ai/artifact/MA4pUQkbvPq3RREdwJkpAz: "유니티에
    /// 넣어줘"): the lobby's look for the IMGUI match HUD - smoked glass inside a thin gold line (NetworkHud.uss design A),
    /// gold kickers, Black Han Sans for numbers and titles, the lobby's chess icons, a drawn mouse and keyboard keys. Shared
    /// by the Pawn Rush standings, skill bar, stamina bar, grab cue and mini-game card. Everything is laid out on the
    /// canvas's 1280 x 720 and scaled by the screen's height (<see cref="Scale"/>); sizes passed in are pixels already
    /// scaled. Boxes are square ("폰러는 네모 박스로"), rounded only as much as the canvas's 4 px.
    /// </summary>
    public static class HudGlass
    {
        public static readonly Color Glass = new Color(14 / 255f, 12 / 255f, 10 / 255f, .88f),
            Line = new Color(217 / 255f, 174 / 255f, 98 / 255f, .55f),
            Kick = Hex(0xD9AE62), Gold = Hex(0xE9C46A), GoldText = Hex(0xFFE9B8), Ivory = Hex(0xF3EBDD),
            Dark = Hex(0x15110E), Ours = Hex(0x8EC5F0), Theirs = Hex(0xEF8D8D);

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

        /// <summary>The lobby's glass box: smoked glass inside a 1 px gold line (scaled), corners of the canvas's 4 px.</summary>
        public static void Box(Rect r, float s, float radius = 4f) => Box(r, s, Glass, Line, radius);

        public static void Box(Rect r, float s, Color glass, Color line, float radius = 4f)
        {
            float w = Mathf.Max(1f, s);
            Round(r, line, radius * s, w);
            Round(new Rect(r.x + w, r.y + w, r.width - 2f * w, r.height - 2f * w), glass, Mathf.Max(0f, radius * s - w));
        }

        /// <summary>The canvas's drop shadow under a box: a few faint dark layers, growing, set a little down.</summary>
        public static void Shadow(Rect r, float s, float blur = 8f, float down = 4f, float alpha = .45f)
        {
            for (int i = 3; i >= 1; i--)
            {
                float g = blur * s * i / 3f;
                Round(new Rect(r.x - g * .5f, r.y + down * s - g * .5f, r.width + g, r.height + g), new Color(0f, 0f, 0f, alpha / 3f), 4f * s + g * .5f);
            }
        }

        /// <summary>A rounded pill (the "나" and "우리 팀" tags).</summary>
        public static void Pill(Rect r, Color fill) => Round(r, fill, r.height * .5f);

        // ---------------------------------------------------------------- text

        static GUIStyle words;
        static readonly GUIContent content = new GUIContent();

        /// <summary>The body font of the language shown.</summary>
        public static Font Body => RuntimePanels.BodyFont;

        /// <summary>The display face (Black Han Sans) when it has every letter of <paramref name="text"/> and the language
        /// shown uses it, else the body font.</summary>
        public static Font Display(string text)
        {
            var face = RuntimePanels.DisplayFace;
            return face != null && DisplayGlyphs.Covers(text ?? "") ? face : RuntimePanels.BodyFont;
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
            // the display face has one weight; a fake bold on it smears
            words.fontStyle = bold && font != RuntimePanels.DisplayFont ? FontStyle.Bold : FontStyle.Normal;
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
            GUI.color = new Color(colour.r, colour.g, colour.b, colour.a * old.a);
            GUI.Label(r, text, style);
            GUI.color = old;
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

        /// <summary>A keyboard key, drawn: a dark base with a light edge and a lighter face set in, more at the bottom.</summary>
        public static void KeyCap(Rect r, string key, float s)
        {
            Round(r, Hex(0x17120E), 5f * s);
            Round(r, new Color(243 / 255f, 235 / 255f, 221 / 255f, .55f), 5f * s, Mathf.Max(1f, s));
            var face = new Rect(r.x + 2f * s + 1f, r.y + 1f * s + 1f, r.width - 4f * s - 2f, r.height - 5f * s - 2f);
            Round(face, Hex(0x3B322A), 3f * s);
            Round(new Rect(face.x, face.y, face.width, face.height * .5f), new Color(1f, 1f, 1f, .05f), 3f * s);
            Text(face, key, Body, 11f * s, Ivory, TextAnchor.MiddleCenter, true);
        }

        static readonly Dictionary<string, Texture2D> baked = new Dictionary<string, Texture2D>();

        /// <summary>The controls' mouse (the canvas's 18 x 26 drawing), its left or right button lit gold, baked at
        /// <paramref name="height"/> px.</summary>
        public static Texture2D Mouse(bool right, float height) => Bake("mouse" + right, height, 18f, 26f, (u, v, aa) => MousePixel(u, v, aa, 0f, right, true, false));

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
        static Color MousePixel(float u, float v, float aa, float ox, bool right, bool wheel, bool ticks)
        {
            var line = new Color(243 / 255f, 235 / 255f, 221 / 255f, ticks ? .8f : .7f);
            float mid = ox + 9f;
            float body = BoxSdf(u, v, ox + 1f, 1f, ox + 17f, 25f, 8f);
            Color fill = ticks ? Hex(0x2C241E) : Color.Lerp(Hex(0x4B4137), Hex(0x1F1914), v / 26f);
            Color c = Over(Color.clear, fill, (.5f * aa - body) / aa);
            float inside = BoxSdf(u, v, ox + 1.5f, 1.5f, ox + 16.5f, 24.5f, 7.5f);
            bool lit = v < 11f && (right ? u > mid : u < mid);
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
            var edge = Hex(0x3A2A12);
            Color c = Over(Color.clear, edge, (.5f * aa - (d - .5f)) / aa);
            c = Over(c, Gold, (.5f * aa - d) / aa);
            float band = BoxSdf(u, v, 2f, 13.5f, 18f, 16f, 1f);
            c = Over(c, Gold, (.5f * aa - band) / aa);
            return c;
        }
    }
}

using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1008 (user 12-05, the HUD canvas "B안 3차" https://claude.ai/artifact/46snCY5CkgdbtcVEe1jTJ6 after the user's own
    /// touch-up: "이제 유니티에 넣어줘"): the match HUD in the lobby's look - smoked glass, a thin gold line, gold kickers
    /// (NetworkHud.uss design A). Laid out on the canvas's 1280 x 720 and scaled with the screen's height:
    /// <list type="bullet">
    /// <item>the score at the top: two leaning glass plates, this player's side always on the left tinted sky with a sky
    /// sliver, the other side on the right tinted rose; the words are only "백팀" / "흑팀" with the king's icon (user:
    /// "우리팀 상대팀 색 구분해 글로 쓰지는 마"); between them the clock plate with a gold rim ("먼저 10점" over the time
    /// left, red rim and time in the last 30 s, "먼저 1점" over "서든데스");</item>
    /// <item>under each plate that side's pieces as bare chess icons (no cards: "여기 카드 지워주고"), mine underlined in
    /// gold, a piece that is out dim with the seconds until it is back;</item>
    /// <item>the fall log at the top right: a leaning row per fall (who, the skill's icon or a sword, who fell), mine
    /// edged in gold with a "나" chip, five at most, each fading after FeedLife;</item>
    /// <item>the big stamp on a diagonal glass band between gold hairlines, with the king and "백팀 +1" over it on a fall - only the
    /// falls this player made or took and the skills' named moments (the other falls are the log's);</item>
    /// <item>at the bottom right the F and E skills as their icons with no plate (user: "사다리꼴로 하지 말고 없애주고"),
    /// a gold ring when ready, the key as a small cap on the corner, a bar and the name under each; 28 px to their right,
    /// 24 px in from the screen's edge, the controls drawn as a mouse with its left button lit and as keyboard keys,
    /// without "·" (user 12-05; moved from the middle the same day: "오른쪽 하단으로");</item>
    /// <item>while out: "n초 뒤 돌아옵니다" with a bar and a darkened edge.</item>
    /// </list>
    /// The name tags over the heads stay as they were (user 12-05: "이름표는 바꾸면 안된다"). Everything here is baked
    /// into small textures once per screen height (<see cref="GlassScale"/>).
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        static readonly Color HudGlass = new Color(14 / 255f, 12 / 255f, 10 / 255f, .9f),
            HudLine = new Color(217 / 255f, 174 / 255f, 98 / 255f, .55f), HudLineSoft = new Color(217 / 255f, 174 / 255f, 98 / 255f, .35f),
            HudKick = SwordFightShapes.Hex("#d9ae62"), HudGold = SwordFightShapes.Hex("#e9c46a"), HudGoldText = SwordFightShapes.Hex("#ffe9b8"),
            HudIvory = SwordFightShapes.Hex("#f3ebdd"), HudIvorySoft = new Color(243 / 255f, 235 / 255f, 221 / 255f, .62f),
            HudDark = SwordFightShapes.Hex("#15110e"), HudLate = SwordFightShapes.Hex("#ff8a7a"),
            HudOurs = SwordFightShapes.Hex("#8ec5f0"), HudTheirs = SwordFightShapes.Hex("#ef8d8d"),
            HudOursTint = new Color(12 / 255f, 24 / 255f, 36 / 255f, .94f), HudTheirsTint = new Color(36 / 255f, 12 / 255f, 12 / 255f, .94f),
            HudRowFill = new Color(20 / 255f, 13 / 255f, 8 / 255f, .92f), HudStampDrop = SwordFightShapes.Hex("#3a2610"),
            HudStampTitle = SwordFightShapes.Hex("#f6d99a"), HudStampLine = new Color(224 / 255f, 184 / 255f, 112 / 255f, .62f);   // R1206: the big stamp's gold

        /// <summary>The canvas is 1280 x 720; everything scales with the screen's height.</summary>
        static float HudScale(float h) => Mathf.Clamp(h / 720f, 0.7f, 2.4f);
        static int Px(float v, float s) => Mathf.Max(1, Mathf.RoundToInt(v * s));

        float glassScale = -1f;
        readonly Dictionary<string, Texture2D> glass = new Dictionary<string, Texture2D>();
        GUIStyle glassSliced;

        /// <summary>A new screen height drops the baked textures (they are baked at the pixel size they are drawn).</summary>
        void GlassScale(float s)
        {
            if (glassSliced == null) glassSliced = new GUIStyle();
            if (Mathf.Abs(s - glassScale) < 0.0005f) return;
            DropGlass();
            glassScale = s;
        }

        void DropGlass()
        {
            foreach (var t in glass.Values) if (t != null) Destroy(t);
            glass.Clear();
        }

        Texture2D Baked(string key, Func<Texture2D> make)
        {
            if (!glass.TryGetValue(key, out var t) || t == null) glass[key] = t = make();
            return t;
        }

        // ---------------------------------------------------------------- baking

        static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        /// <summary>A plate leaning like the canvas's clip-path polygon(l 0, 100% 0, 100% - l 100%, 0 100%) - the top edge
        /// set <paramref name="lean"/> px to the right - with a <paramref name="line"/> px rim. fill(u, v) is the inside at
        /// (0..1 across, 0..1 down). A sliver: a 3 px stripe 6 px in from the left (-1) or right (1) slanted edge.</summary>
        static Texture2D Slant(int w, int h, float lean, float line, Color rim, Func<float, float, Color> fill,
                               int sliverSide = 0, Color sliver = default, float s = 1f)
        {
            var t = NewTex(w, h);
            var px = new Color[w * h];
            float cos = Mathf.Cos(Mathf.Atan2(lean, h));
            for (int y = 0; y < h; y++)
            {
                float down = h - y - 0.5f, v = down / h;
                float left = lean * (1f - v), right = w - lean * v;
                for (int x = 0; x < w; x++)
                {
                    float cx = x + 0.5f;
                    float d = Mathf.Min(Mathf.Min(cx - left, right - cx) * cos, Mathf.Min(down, h - down));
                    float cover = Mathf.Clamp01(d + 0.5f);
                    if (cover <= 0f) { px[y * w + x] = Color.clear; continue; }
                    Color inner = fill(cx / w, v);
                    if (sliverSide != 0)
                    {
                        float from = (sliverSide < 0 ? cx - left : right - cx) * cos;
                        float on = Mathf.Clamp01(Mathf.Min(from - 6f * s, 9f * s - from) + 0.5f);
                        inner = Color.Lerp(inner, sliver, on);
                    }
                    Color c = Color.Lerp(rim, inner, Mathf.Clamp01(d - line + 0.5f));
                    c.a *= cover;
                    px[y * w + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Signed distance to a rounded box (x0, y0)-(x1, y1), radius r; &lt; 0 inside. y runs down.</summary>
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

        /// <summary>A skill slot's ring: a line just outside a rounded square of <paramref name="size"/> px (box-shadow
        /// 0 0 0 line) and a soft glow of <paramref name="glow"/> px; transparent inside.</summary>
        static Texture2D Ring(int size, int pad, float radius, float line, Color lineColour, float glow, Color glowColour)
        {
            int w = size + 2 * pad;
            var t = NewTex(w, w);
            var px = new Color[w * w];
            for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = BoxSdf(x + 0.5f, w - y - 0.5f, pad, pad, pad + size, pad + size, radius);   // > 0 outside
                    Color c = Color.clear;
                    if (glow > 0f && d > 0f)
                    {
                        float sigma = glow * 0.5f, g = Mathf.Exp(-(d * d) / (2f * sigma * sigma));
                        c = new Color(glowColour.r, glowColour.g, glowColour.b, glowColour.a * g);
                    }
                    float ring = Mathf.Clamp01(Mathf.Min(d + 0.5f, line - d + 0.5f));
                    px[y * w + x] = Over(c, lineColour, ring);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>A keyboard key, drawn: a dark rounded base with a light edge and a lighter top face set in (more at the
        /// bottom, so it reads as a key that can be pressed). Sliced across, for longer key names.</summary>
        static Texture2D KeyCapTex(int w, int h, float s)
        {
            var t = NewTex(w, h);
            var px = new Color[w * h];
            var baseFill = SwordFightShapes.Hex("#17120e");
            var edge = new Color(243 / 255f, 235 / 255f, 221 / 255f, .55f);
            Color top = SwordFightShapes.Hex("#4b4137"), bottom = SwordFightShapes.Hex("#2c241e");
            float b = Mathf.Max(1f, s);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = h - y - 0.5f;
                    float outer = BoxSdf(fx, fy, 0f, 0f, w, h, 5f * s);
                    Color c = Over(Color.clear, baseFill, 0.5f - outer);
                    c = Over(c, edge, Mathf.Clamp01(0.5f - outer) * Mathf.Clamp01(outer + b + 0.5f));
                    float face = BoxSdf(fx, fy, b + 2f * s, b + 1f * s, w - b - 2f * s, h - b - 4f * s, 3f * s);
                    c = Over(c, Color.Lerp(top, bottom, fy / h), 0.5f - face);
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>A mouse with its left button lit (the canvas's 18 x 26 drawing).</summary>
        /// <summary>R1039: right - its right button gold (the queen's sacrifice). R1114: hold - "꾹" drawn over it, two short
        /// gold strokes pressing down onto the lit button above the mouse (the texture is 8 px taller for them).</summary>
        static Texture2D MouseTex(float s, bool right = false, bool hold = false)
        {
            float extra = hold ? 8f : 0f;
            int w = Px(18, s), h = Px(26f + extra, s);
            float k = w / 18f;
            var t = NewTex(w, h);
            var px = new Color[w * h];
            Color top = SwordFightShapes.Hex("#4b4137"), bottom = SwordFightShapes.Hex("#1f1914");
            var line = new Color(243 / 255f, 235 / 255f, 221 / 255f, .7f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / k, v = (h - y - 0.5f) / k - extra, aa = 1f / k;
                    float body = BoxSdf(u, v, 1f, 1f, 17f, 25f, 8f);
                    Color c = Over(Color.clear, Color.Lerp(top, bottom, v / 26f), (0.5f * aa - body) / aa);
                    float inside = BoxSdf(u, v, 1.5f, 1.5f, 16.5f, 24.5f, 7.5f);
                    if ((right ? u > 9f : u < 9f) && v < 11f)
                        c = Over(c, HudGold, Mathf.Min((0.5f * aa - inside) / aa, (right ? u - 9f : 9f - u) / aa + 0.5f, (11f - v) / aa + 0.5f));
                    float seam = Mathf.Min(v <= 11f ? Mathf.Abs(u - 9f) : 99f, Mathf.Abs(v - 11f));
                    if (inside < 0f) c = Over(c, line, (0.5f - seam) / aa + 0.5f);
                    float wheel = BoxSdf(u, v, 8f, 4f, 10f, 8f, 1f);
                    c = Over(c, HudDark, (0.5f * aa - wheel) / aa);
                    c = Over(c, line, (0.5f - Mathf.Abs(body)) / aa + 0.5f);
                    if (hold)
                    {
                        // Two short strokes over the lit button's middle (u 13.5, or 4.5 on the left), pointing down at it:
                        // the press held.
                        float bx = right ? 13.5f : 4.5f;
                        for (int m = -1; m <= 1; m += 2)
                        {
                            float sx = bx + m * 2.2f;
                            float d = SegSdf(u, v, sx, -1.2f, sx + m * 1.1f, -6.2f) - .7f;
                            c = Over(c, HudGold, (0.5f * aa - d) / aa);
                        }
                    }
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>The fall log's mark for a fall by the sword (no skill): a small blade on a dark square like the
        /// skill icons' frame.</summary>
        static Texture2D SwordMarkTex(float s)
        {
            int w = Px(22, s);
            float k = w / 22f;
            var t = NewTex(w, w);
            var px = new Color[w * w];
            var frame = new Color(30 / 255f, 24 / 255f, 18 / 255f, .95f);
            var grip = SwordFightShapes.Hex("#8a6a3a");
            for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / k, v = (w - y - 0.5f) / k, aa = 1f / k;
                    float box = BoxSdf(u, v, 0f, 0f, 22f, 22f, 4f);
                    Color c = Over(Color.clear, frame, (0.5f * aa - box) / aa);
                    c = Over(c, HudLine, Mathf.Clamp01((0.5f * aa - box) / aa) * Mathf.Clamp01((box + 1f) / aa + 0.5f));
                    c = Over(c, HudIvory, (1.1f - SegSdf(u, v, 7f, 15f, 17.5f, 4.5f)) / aa + 0.5f);
                    c = Over(c, grip, (0.9f - SegSdf(u, v, 6.2f, 15.8f, 4f, 18f)) / aa + 0.5f);
                    c = Over(c, HudGold, (0.9f - SegSdf(u, v, 4.6f, 12.6f, 9.4f, 17.4f)) / aa + 0.5f);
                    c = Over(c, HudGold, (1.3f - new Vector2(u - 3.6f, v - 18.4f).magnitude) / aa + 0.5f);
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>A strip whose alpha follows profile(0..1 along it); vertical strips run top to bottom.</summary>
        static Texture2D Strip(int length, bool vertical, Color colour, Func<float, float> profile)
        {
            var t = vertical ? NewTex(1, length) : NewTex(length, 1);
            for (int i = 0; i < length; i++)
            {
                var c = colour;
                c.a *= profile((i + 0.5f) / length);
                if (vertical) t.SetPixel(0, length - 1 - i, c); else t.SetPixel(i, 0, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D VignetteTex()
        {
            const int n = 128;
            var t = NewTex(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2((x + 0.5f) / n - 0.5f, (y + 0.5f) / n - 0.5f).magnitude / (0.5f * 1.41421f);
                    t.SetPixel(x, y, new Color(0f, 0f, 0f, 0.6f * Mathf.Clamp01((r - 0.5f) / 0.5f)));
                }
            t.Apply();
            return t;
        }

        // ---------------------------------------------------------------- icons

        static readonly Dictionary<string, Texture2D> hudIcons = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> hudIconsMissing = new HashSet<string>();

        static Texture2D LoadIcon(string path)
        {
            if (hudIcons.TryGetValue(path, out var t) && t != null) return t;
            if (hudIconsMissing.Contains(path)) return null;
            t = Resources.Load<Texture2D>(path);
            if (t == null)
            {
                hudIconsMissing.Add(path);
                Debug.LogWarning("[소드 파이트 HUD] 아이콘이 없습니다: Resources/" + path);
                return null;
            }
            hudIcons[path] = t;
            return t;
        }

        /// <summary>The lobby's chess icons (Resources/Loading/ChessIcons), the name tags' own drawing if one is missing.</summary>
        static Texture2D ChessIcon(PieceKind kind, int team)
        {
            var t = LoadIcon("Loading/ChessIcons/" + kind + (team == 1 ? "_Black" : "_White"));
            return t != null ? t : MatchNameplate.Icon(kind, team != 1);
        }

        /// <summary>R1008: the skill icons, a set a team (R1163: drawn by Tools/SkillIcons/sword-icons.html), in
        /// Resources/SwordFightSkillIcons. Null for a piece with no such skill (the pawn).</summary>
        static Texture2D SkillIcon(PieceKind kind, bool edge, int team)
        {
            string file = kind switch
            {
                PieceKind.King => edge ? "SF_King_E_Return" : "SF_King_F_Counter",
                PieceKind.Queen => edge ? "SF_Queen_E_CheckmateFlash" : "SF_Queen_F_Skewer",
                PieceKind.Rook => edge ? "SF_Rook_E_WallCollapse" : "SF_Rook_F_FileBarrage",
                PieceKind.Bishop => edge ? "SF_Bishop_E_DiagonalSlide" : "SF_Bishop_F_TwinBladeX",
                PieceKind.Knight => edge ? "SF_Knight_E_CliffReversal" : "SF_Knight_F_ForkDive",
                _ => null,
            };
            return file == null ? null : LoadIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/") + file);
        }

        /// <summary>R1163: the ultimate's picture, a set a team (CodexSkillMedia's names). Null for the pawn, and for the
        /// versions whose ultimate is not the Pawn Rush one it shows.</summary>
        static Texture2D UltIcon(PieceKind kind, int team)
        {
            string file = SwordReworkNow.Has(SwordFeature.RushUlt) ? CodexSkillMedia.SwordUltFile(kind) : null;
            return file == null ? null : LoadIcon("SwordFightSkillIcons/" + (team == 1 ? "Black/" : "White/") + file);
        }

        // ---------------------------------------------------------------- small drawing helpers

        static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * old.a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>A texture stretched over the rect, darkened by brightness (IMGUI has no grey-out), under GUI.color's alpha.</summary>
        static void Image(Rect r, Texture tex, float brightness = 1f, float alpha = 1f, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (tex == null || Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(brightness, brightness, brightness, alpha * old.a);
            GUI.DrawTexture(r, tex, mode);
            GUI.color = old;
        }

        /// <summary>A chess icon kept to its own shape inside the rect (the name tags' drawing is 40 x 64).</summary>
        static void Icon(Rect r, Texture tex, float brightness = 1f, float alpha = 1f) => Image(r, tex, brightness, alpha, ScaleMode.ScaleToFit);

        /// <summary>Text under GUI.color's alpha (Text sets the colour outright), so a fading row fades its words too.</summary>
        void Words(Rect r, string text, GUIStyle style, float size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter) =>
            Text(r, text, style, Mathf.Max(1, Mathf.RoundToInt(size)), new Color(colour.r, colour.g, colour.b, colour.a * GUI.color.a), anchor);

        /// <summary>A texture sliced across only (its ends kept, its middle stretched), drawn at its own height.</summary>
        void Sliced(Rect r, Texture2D tex, int ends)
        {
            if (Event.current.type != EventType.Repaint) return;
            glassSliced.normal.background = tex;
            glassSliced.border = new RectOffset(ends, ends, 0, 0);
            glassSliced.Draw(r, false, false, false, false);
        }

        float Measure(GUIStyle style, string text, float size)
        {
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            return style.CalcSize(new GUIContent(text)).x;
        }

        /// <summary>A line of text with a soft dark copy under it (the canvas's text-shadow).</summary>
        void Lit(Rect r, string text, GUIStyle style, float size, Color colour, TextAnchor anchor, float drop = 1f, float alpha = 1f)
        {
            var old = GUI.color;
            Text(new Rect(r.x, r.y + drop, r.width, r.height), text, style, Mathf.RoundToInt(size), new Color(0f, 0f, 0f, 0.75f * alpha * colour.a * old.a), anchor);
            Text(r, text, style, Mathf.RoundToInt(size), new Color(colour.r, colour.g, colour.b, colour.a * alpha * old.a), anchor);
        }

        // ---------------------------------------------------------------- the score, the clock, the rosters

        void DrawScoreGlass(float w, float s, int myTeam)
        {
            float cx = w * 0.5f;
            int ourScore = myTeam == 1 ? view.Black : view.White, theirScore = myTeam == 1 ? view.White : view.Black;
            int pw = Px(240, s), ph = Px(58, s);
            float lean = 16f * s, line = Mathf.Max(1f, s);
            var ours = Baked("score-ours", () => Slant(pw, ph, lean, line, HudLine, (u, v) => Color.Lerp(HudOursTint, HudGlass, u / 0.62f), -1, HudOurs, s));
            var theirs = Baked("score-theirs", () => Slant(pw, ph, lean, line, HudLine, (u, v) => Color.Lerp(HudTheirsTint, HudGlass, (1f - u) / 0.62f), 1, HudTheirs, s));
            var left = new Rect(Mathf.Round(cx - 300f * s), Mathf.Round(16f * s), pw, ph);
            var right = new Rect(Mathf.Round(cx + 60f * s), left.y, pw, ph);
            Image(left, ours);
            Image(right, theirs);
            ScoreSide(left, true, myTeam, ourScore, HudOurs, s);
            ScoreSide(right, false, 1 - myTeam, theirScore, HudTheirs, s);

            // The clock: a gold rim, red in the last 30 s (the ticks of the last 10 are StepClockSound's).
            bool late = view.Phase == SwordPhase.Playing && Remaining <= 30f;
            int cw = Px(156, s), chh = Px(70, s);
            var clockTex = Baked(late ? "clock-late" : "clock", () => Slant(cw, chh, lean, Mathf.Max(1f, 1.5f * s), late ? HudLate : HudGold,
                (u, v) => Color.Lerp(new Color(30 / 255f, 24 / 255f, 18 / 255f, .96f), new Color(14 / 255f, 12 / 255f, 10 / 255f, .96f), v)));
            var clock = new Rect(Mathf.Round(cx - 78f * s), Mathf.Round(10f * s), cw, chh);
            Image(clock, clockTex);
            bool sudden = view.Phase == SwordPhase.SuddenDeath;
            // JY-sword-rework: a time match has no target, so no kicker - R1019 (2026-12-07, the user: "글이 삐져 나와서 글은
            // 지워줘"): its "4분 · 더 많이 떨어뜨리면 승리" ran past the plate even shrunk, so the plate shows the time alone.
            if (!(settings.Rework && !sudden && settings.Target <= 0))
                Words(new Rect(clock.x, clock.y + 9f * s, clock.width, 16f * s), Loc.F("먼저 {0}점", sudden ? 1 : settings.Target),
                      bodyStyle, Mathf.RoundToInt(10f * s), HudKick);
            if (sudden)
                Lit(new Rect(clock.x, clock.y + 25f * s, clock.width, 36f * s), Loc.T("서든데스"), displayStyle, 24f * s, HudGoldText, TextAnchor.MiddleCenter);
            else
            {
                int left2 = Mathf.Max(0, Mathf.CeilToInt(Remaining));
                Lit(new Rect(clock.x, clock.y + 25f * s, clock.width, 36f * s), $"{left2 / 60}:{left2 % 60:00}", displayStyle, 34f * s, late ? HudLate : HudGoldText, TextAnchor.MiddleCenter);
            }
            if (settings.Rework) DrawDoubleBadge(clock, s);   // JY-sword-rework: "2배" while a fall scores two
            if (settings.Rework) DrawBoxCount(clock, s);      // 2026-12-06 (UltBox): falls until the next box

            // The gold seam under the clock.
            if (Event.current.type == EventType.Repaint)
            {
                var seam = Baked("seam", () => Strip(32, true, HudGold, t => 1f - t));
                var keep = GUI.matrix;
                var at = new Rect(cx - 1f * s, 82f * s, Mathf.Max(1f, 2f * s), 40f * s);
                GUIUtility.RotateAroundPivot(13.6f, at.center);
                Image(new Rect(at.x - 2f * s, at.y, at.width + 4f * s, at.height), seam, 1f, 0.35f);
                Image(at, seam);
                GUI.matrix = keep;
            }
        }

        // One side's words and score in its plate: [king] 흑팀  5 on the left, 7  백팀 [king] on the right.
        void ScoreSide(Rect plate, bool leftSide, int team, int score, Color tint, float s)
        {
            string label = team == 1 ? Loc.T("흑팀") : Loc.T("백팀");
            string number = score.ToString();
            float nw = Measure(displayStyle, number, 44f * s), lw = Measure(bodyStyle, label, 12f * s), icon = 20f * s;
            float cy = plate.center.y;
            float x;
            if (leftSide)
            {
                float end = plate.xMax - 38f * s;
                Lit(new Rect(end - nw - 4f * s, plate.y, nw + 8f * s, plate.height), number, displayStyle, 44f * s, HudIvory, TextAnchor.MiddleCenter, 2f);
                x = end - nw - 16f * s - lw;
                Words(new Rect(x - 2f * s, cy - 10f * s, lw + 4f * s, 20f * s), label, bodyStyle, Mathf.RoundToInt(12f * s), tint);
                Icon(new Rect(x - 6f * s - icon, cy - icon / 2f, icon, icon), ChessIcon(PieceKind.King, team));
            }
            else
            {
                x = plate.x + 38f * s;
                Lit(new Rect(x - 4f * s, plate.y, nw + 8f * s, plate.height), number, displayStyle, 44f * s, HudIvory, TextAnchor.MiddleCenter, 2f);
                x += nw + 16f * s;
                Words(new Rect(x - 2f * s, cy - 10f * s, lw + 4f * s, 20f * s), label, bodyStyle, Mathf.RoundToInt(12f * s), tint);
                Icon(new Rect(x + lw + 6f * s, cy - icon / 2f, icon, icon), ChessIcon(PieceKind.King, team));
            }
        }

        readonly List<SwordMatchFighter> rosterOurs = new List<SwordMatchFighter>(), rosterTheirs = new List<SwordMatchFighter>();

        /// <summary>Under each plate its side's pieces, bare: mine last on the left (next to the clock), a piece that is
        /// out dim with its seconds.</summary>
        void DrawRosters(float w, float s, int myTeam)
        {
            // R1019 (2026-12-07, the user: "위에 UI랑 겹치는데 기물 모양 아이콘 지워줘"): while 확장판's box count shows
            // under the clock (DrawBoxCount, as wide as its words) it sits on the pieces next to the clock - the row goes.
            if (BoxesOn && Live(view.Phase)) return;
            rosterOurs.Clear();
            rosterTheirs.Clear();
            SwordMatchFighter? self = null;
            foreach (var f in view.Fighters)
            {
                if (!game.Fighters.TryGetValue(f.Id, out var fighter) || fighter == null) continue;
                if (f.Id == game.LocalId) { self = f; continue; }
                (fighter.Pawn.Team == myTeam ? rosterOurs : rosterTheirs).Add(f);
            }
            if (self.HasValue) rosterOurs.Add(self.Value);
            float cx = w * 0.5f, size = 24f * s, gap = 8f * s, y = Mathf.Round(84f * s);
            float x = cx - 36f * s - (rosterOurs.Count * (size + gap) - gap);
            foreach (var f in rosterOurs) { RosterPiece(new Rect(Mathf.Round(x), y, size, 30f * s), f, myTeam, s); x += size + gap; }
            x = cx + 36f * s;
            foreach (var f in rosterTheirs) { RosterPiece(new Rect(Mathf.Round(x), y, size, 30f * s), f, 1 - myTeam, s); x += size + gap; }
        }

        void RosterPiece(Rect r, SwordMatchFighter f, int team, float s)
        {
            bool waiting = view.Phase == SwordPhase.Pick && !f.Picked;
            var piece = waiting ? PieceKind.Pawn : f.Piece;
            bool out_ = !f.Alive && Live(view.Phase);
            var iconRect = new Rect(r.x, r.y, r.width, r.width);
            Icon(new Rect(iconRect.x, iconRect.y + 1.5f * s, iconRect.width, iconRect.height), ChessIcon(piece, team), 0f, out_ || waiting ? 0.25f : 0.6f);   // its shadow
            Icon(iconRect, ChessIcon(piece, team), 1f, out_ ? 0.35f : waiting ? 0.5f : 1f);
            if (f.Id == game.LocalId)
            {
                Fill(new Rect(r.x + 1f * s, r.yMax - 3f * s, r.width - 2f * s, 4f * s), new Color(HudGold.r, HudGold.g, HudGold.b, 0.3f));
                Fill(new Rect(r.x + 3f * s, r.yMax - 2f * s, r.width - 6f * s, Mathf.Max(1f, 2f * s)), HudGold);
            }
            if (out_)
            {
                int left = Mathf.Max(1, Mathf.CeilToInt(LeftFor(f)));
                Lit(new Rect(r.xMax - 13f * s, r.y + 12f * s, 16f * s, 13f * s), left.ToString(), bodyStyle, 10f * s, HudIvory, TextAnchor.MiddleRight);
            }
        }

        // ---------------------------------------------------------------- the fall log

        struct FeedRow
        {
            public float At;
            public ulong Victim, Credit;
            public string VictimName, CreditName;
            public PieceKind VictimPiece, CreditPiece, CausePiece;
            public int VictimTeam, CreditTeam;
            public SwordCause Cause;
        }

        const float FeedLife = 8f;
        const int FeedMax = 5;
        readonly List<FeedRow> feedRows = new List<FeedRow>();

        void AddFeedRow(SwordFeed e)
        {
            game.Fighters.TryGetValue(e.Victim, out var victim);
            SwordFightPawn credit = null;
            if (e.Credit != 0) game.Fighters.TryGetValue(e.Credit, out credit);
            feedRows.Insert(0, new FeedRow
            {
                At = Time.time,
                Victim = e.Victim, Credit = e.Credit,
                VictimName = NameOf(e.Victim), CreditName = e.Credit == 0 ? "" : NameOf(e.Credit),
                VictimPiece = victim != null && victim.Pawn != null ? victim.Pawn.Piece : PieceKind.Pawn,
                CreditPiece = credit != null && credit.Pawn != null ? credit.Pawn.Piece : (PieceKind)e.CausePiece,
                VictimTeam = e.VictimTeam,
                CreditTeam = credit != null && credit.Pawn != null ? credit.Pawn.Team : 1 - e.VictimTeam,
                Cause = e.Cause, CausePiece = (PieceKind)e.CausePiece,
            });
            if (feedRows.Count > FeedMax) feedRows.RemoveRange(FeedMax, feedRows.Count - FeedMax);
        }

        Texture2D CauseMark(FeedRow row, float s)
        {
            Texture2D icon = row.Cause switch
            {
                SwordCause.Skill => SkillIcon(row.CausePiece, false, row.CreditTeam),
                SwordCause.Edge => SkillIcon(row.CausePiece, true, row.CreditTeam),
                SwordCause.Collapse => SkillIcon(PieceKind.Rook, true, row.CreditTeam),
                // JY-sword-rework: the board shows a rook, an ultimate without a picture its piece (a charged cut is the sword's).
                SwordCause.Ultimate => UltIcon(row.CausePiece, row.CreditTeam) ?? ChessIcon(row.CausePiece, row.CreditTeam),
                SwordCause.Board => ChessIcon(PieceKind.Rook, row.CreditTeam),
                _ => null,
            };
            return icon != null ? icon : Baked("sword-mark", () => SwordMarkTex(s));
        }

        void DrawFeed(float w, float s)
        {
            for (int i = feedRows.Count - 1; i >= 0; i--)
                if (Time.time - feedRows[i].At > FeedLife) feedRows.RemoveAt(i);
            if (feedRows.Count == 0) return;
            int rh = Px(30, s), ends = Mathf.CeilToInt(10f * s) + 4;
            float line = Mathf.Max(1f, s);
            // R1100: under the performance line top right while it is up (PerfLine, only for who switched it on): 16 → 48.
            float y = Mathf.Round(16f * s + PerfLine.Drop), right = w - 16f * s;
            float nameSize = 13f * s, icon = 16f * s, mark = 22f * s, gap = 5f * s;
            for (int i = 0; i < feedRows.Count; i++)
            {
                var row = feedRows[i];
                bool self = row.Credit == 0;
                bool byMe = !self && row.Credit == game.LocalId, ofMe = row.Victim == game.LocalId;
                float alpha = (i < 3 ? 1f : i == 3 ? 0.8f : 0.6f) * Mathf.Clamp01(FeedLife - (Time.time - row.At)) * (self ? 0.75f : 1f);
                string me = Loc.T("나");
                float chipW = Measure(bodyStyle, me, 10f * s) + 10f * s;
                float width;
                if (self)
                    width = icon + gap + Measure(bodyStyle, row.VictimName, nameSize) + gap + Measure(bodyStyle, Loc.T("스스로 떨어짐"), nameSize);
                else
                    width = icon + gap + Measure(bodyStyle, row.CreditName, nameSize) + (byMe ? gap + chipW : 0f) + gap + 4f * s + mark + 4f * s + gap
                          + icon + gap + Measure(bodyStyle, row.VictimName, nameSize) + (ofMe ? gap + chipW : 0f);
                width += 36f * s;
                var r = new Rect(Mathf.Round(right - width), y, Mathf.Round(width), rh);
                string kind = byMe ? "feed-mine" : ofMe ? "feed-me" : "feed";
                Color rim = byMe ? HudGold : ofMe ? new Color(243 / 255f, 235 / 255f, 221 / 255f, .8f) : HudLineSoft;
                var tex = Baked(kind, () => Slant(2 * ends + 4, rh, 10f * s, line, rim, (u, v) => HudRowFill));
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                Sliced(r, tex, ends);
                float x = r.x + 18f * s, cy = r.center.y;
                if (self)
                {
                    Icon(new Rect(x, cy - icon / 2f, icon, icon), ChessIcon(row.VictimPiece, row.VictimTeam));
                    x += icon + gap;
                    x = FeedName(x, cy, row.VictimName, HudIvory, s);
                    x += gap;
                    Words(new Rect(x, cy - 10f * s, Measure(bodyStyle, Loc.T("스스로 떨어짐"), nameSize) + 2f, 20f * s), Loc.T("스스로 떨어짐"), bodyStyle, Mathf.RoundToInt(nameSize), HudIvorySoft, TextAnchor.MiddleLeft);
                }
                else
                {
                    Icon(new Rect(x, cy - icon / 2f, icon, icon), ChessIcon(row.CreditPiece, row.CreditTeam));
                    x += icon + gap;
                    x = FeedName(x, cy, row.CreditName, byMe ? HudGoldText : HudIvory, s);
                    if (byMe) x = MeChip(x + gap, cy, me, chipW, HudGold, s);
                    x += gap + 4f * s;
                    Image(new Rect(x, cy - mark / 2f, mark, mark), CauseMark(row, s));
                    x += mark + 4f * s + gap;
                    Icon(new Rect(x, cy - icon / 2f, icon, icon), ChessIcon(row.VictimPiece, row.VictimTeam));
                    x += icon + gap;
                    x = FeedName(x, cy, row.VictimName, HudIvory, s);
                    if (ofMe) MeChip(x + gap, cy, me, chipW, HudIvory, s);
                }
                GUI.color = old;
                y += rh + 5f * s;
            }
        }

        float FeedName(float x, float cy, string name, Color colour, float s)
        {
            float nw = Measure(bodyStyle, name, 13f * s);
            Words(new Rect(x, cy - 10f * s, nw + 2f, 20f * s), name, bodyStyle, Mathf.RoundToInt(13f * s), colour, TextAnchor.MiddleLeft);
            return x + nw;
        }

        float MeChip(float x, float cy, string text, float width, Color fill, float s)
        {
            int ch = Px(16, s);
            var tex = Baked(fill == HudGold ? "chip-gold" : "chip-ivory", () => Rounded(ch * 2, ch, ch / 2f, fill, fill, 0f));
            var r = new Rect(Mathf.Round(x), Mathf.Round(cy - ch / 2f), Mathf.Round(width), ch);
            Sliced(r, tex, ch / 2);
            Words(r, text, bodyStyle, Mathf.RoundToInt(10f * s), HudDark);
            return r.xMax;
        }

        // ---------------------------------------------------------------- the big stamp

        /// <summary>The stamp on a diagonal glass band between two gold hairlines (the canvas's "장외!"): an optional small line
        /// over the title ("백팀 +1" with the king, no box round it since R1206), the title in the title face, a line under it. It pops in from 1.8x and
        /// fades at the end as before.</summary>
        void BandStamp(float w, float h, string title, string sub, float u, string chip, int chipTeam)
        {
            if (string.IsNullOrEmpty(title) || u < 0f || u > 1f) return;
            float s = HudScale(h);
            float sc = 1f, op = 1f;
            if (u < 0.12f) { float q = u / 0.12f; sc = 1.8f - 0.85f * q; op = q; }
            else if (u < 0.2f) sc = 0.95f + 0.05f * (u - 0.12f) / 0.08f;
            else if (u > 0.82f) op = 1f - (u - 0.82f) / 0.18f;
            var pivot = new Vector2(w * 0.5f, h * 0.41f);
            var saved = GUI.matrix;
            var oldColour = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, op);
            // The band and its hairlines tilt; they do not pop (only the words do).
            GUIUtility.RotateAroundPivot(-7f, pivot);
            var band = new Rect(pivot.x - 750f * s, pivot.y - 70f * s, 1500f * s, 140f * s);
            // R1206 (user 12-27: "모양은 그대로 두고 색을 좀 조정해서 퀄리티 있게 해줘 방해가 좀 안되게"): the band was near-black
            // (.9) over its whole length and hid the fight behind it. Now warm amber-brown glass: darkest (.64) only behind
            // the words, .2 to the sides, soft ends. The place, the size, the tilt and the times are the same.
            Image(band, Baked("band", () => Strip(256, false, new Color(52 / 255f, 28 / 255f, 10 / 255f, 1f), t =>
            {
                float off = (t - .5f) / .115f;
                return Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / .3f) * (.2f + .44f * Mathf.Exp(-.5f * off * off));
            })));
            var hair = Baked("hairline", () => Strip(256, false, HudStampLine, t => Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / .4f)));
            Image(new Rect(band.x, band.y, band.width, Mathf.Max(1f, s)), hair);
            Image(new Rect(band.x, band.yMax - Mathf.Max(1f, s), band.width, Mathf.Max(1f, s)), hair);
            GUIUtility.ScaleAroundPivot(Vector2.one * sc, pivot);

            float chipH = string.IsNullOrEmpty(chip) ? 0f : 20f * s, subH = string.IsNullOrEmpty(sub) ? 0f : 20f * s, titleH = 78f * s, gap = 6f * s;
            float total = titleH + (chipH > 0f ? chipH + gap : 0f) + (subH > 0f ? subH + gap : 0f);
            float y = pivot.y - total / 2f;
            if (chipH > 0f)
            {
                // R1206 (user 12-27: "근데 저 UI 상자가 별로 였어"): no box, just the king and the words with a dark drop.
                float tw = Measure(bodyStyle, chip, 13f * s), icon = 16f * s, cx = Mathf.Round(pivot.x - (icon + 5f * s + tw) / 2f);
                Icon(new Rect(cx, y + (chipH - icon) / 2f, icon, icon), ChessIcon(PieceKind.King, chipTeam < 0 ? 0 : chipTeam));
                Lit(new Rect(cx + icon + 5f * s, y, tw + 2f, chipH), chip, bodyStyle, 13f * s, HudStampTitle, TextAnchor.MiddleLeft);
                y += chipH + gap;
            }
            var tr = new Rect(pivot.x - w, y, w * 2f, titleH);
            displayStyle.fontSize = Mathf.RoundToInt(78f * s);
            displayStyle.alignment = TextAnchor.MiddleCenter;
            // R1206: a fine dark edge, so the words read on the pale squares through the clearer glass
            float edge = 1.5f * s;
            GUI.color = new Color(HudStampDrop.r, HudStampDrop.g, HudStampDrop.b, .4f * op);
            GUI.Label(new Rect(tr.x - edge, tr.y, tr.width, tr.height), title, displayStyle);
            GUI.Label(new Rect(tr.x + edge, tr.y, tr.width, tr.height), title, displayStyle);
            GUI.Label(new Rect(tr.x, tr.y - edge, tr.width, tr.height), title, displayStyle);
            GUI.color = new Color(HudStampDrop.r, HudStampDrop.g, HudStampDrop.b, .9f * op);
            GUI.Label(new Rect(tr.x, tr.y + 3f * s, tr.width, tr.height), title, displayStyle);
            GUI.color = new Color(HudStampTitle.r, HudStampTitle.g, HudStampTitle.b, op);
            GUI.Label(tr, title, displayStyle);
            GUI.color = new Color(1f, 1f, 1f, op);
            if (subH > 0f) Lit(new Rect(pivot.x - w, y + titleH + gap, w * 2f, subH), sub, bodyStyle, 15f * s, HudIvory, TextAnchor.MiddleCenter);
            GUI.color = oldColour;
            GUI.matrix = saved;
        }

        // ---------------------------------------------------------------- the bottom: skills, keys, the way back

        // JY-sword-rework: Locked, a slot the clock has not opened yet (확장판's E before 1:00, Q before 2:00).
        enum SlotLook { Ready, Cooling, Quiet, Now, Out, Locked }

        /// <summary>The bottom's shade (always) and the edges' dark while this player is out.</summary>
        void DrawShade(float w, float h, float s, SwordFightPawn me)
        {
            if (me == null || !Live(view.Phase)) return;
            Image(new Rect(0f, h - 200f * s, w, 200f * s), Baked("shade", () => Strip(64, true, Color.black, t => 0.5f * t)));
            if (!me.Alive) Image(new Rect(0f, 0f, w, h), Baked("vignette", VignetteTex));
        }

        /// <summary>The bottom right's size against the 1280 x 720 canvas: every size and gap of the skills and the controls
        /// times this (R1010, user 12-05 after seeing Pawn Rush's in Unity: "스킬 크기랑 조작키 안내가 좀 커 폰 러쉬랑 소드
        /// 파이트 크기를 줄여줘": was 1). The slots 61 px, the keys 21 px high, towards the corner; Pawn Rush's
        /// PawnRushSkillBar.Dock the same.</summary>
        const float DockShrink = 0.8f;

        void DrawDock(float w, float h, float s, SwordFightPawn me)
        {
            if (me == null || me.Pawn == null || !Live(view.Phase)) return;
            float full = s;
            s *= DockShrink;   // the skills and the controls; the way back (in the middle) keeps the full size
            var sk = me.Skills;
            var piece = me.Pawn.Piece;
            int team = me.Pawn.Team;
            bool alive = me.Alive, pawn = piece == PieceKind.Pawn;
            float top = Mathf.Round(h - 142f * s);
            float pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));

            // R1008 (user 12-05: "스킬이랑 조작을 오른쪽 하단으로 옮겨주고 스킬이랑 조작 가이드 사이를 약간만 더 붙여줘"):
            // the controls end 24 px in from the right edge, the skills 28 px to their left (was 48 px, centred); times
            // DockShrink since R1010's "좀 커" (19 and 22 on the canvas).
            float rowH = 26f * s, text = 12f * s;
            string useKey = GameSettings.KeyCap(GameKey.Use), edgeKey = GameSettings.KeyCap(GameKey.Skill);
            // R1114 (user 12-18: "오른쪽 하단에 f e 조작키 지우고 그 밑에 … 꾹 누르는 마우스 표시를 하면 발동 되는 조작 안내를
            // 넣어줘"): the controls are the two mouse rows - the cut (left button) and, where the version charges, the
            // charged cut (the right button held; the settings' 잡기 key). The F and E rows are gone: the skills' own slots
            // carry their keys on their corners.
            bool charge = settings.Rework && settings.Has(SwordFeature.Charge);
            string mouseLine = Loc.T("베기"), chargeLine = Loc.T("꾹 눌러 모아 베기");
            float keysWidth = rowH + 9f * s + Measure(bodyStyle, mouseLine, text);
            if (charge) keysWidth = Mathf.Max(keysWidth, rowH + 9f * s + Measure(bodyStyle, chargeLine, text));
            // JY-sword-rework: the ultimate's slot (Q) goes left of E and pushes F one further left; a pawn has none.
            bool ult = !pawn && settings.Rework && settings.Has(SwordFeature.Ultimate);
            // R1039 (canvas A안): while my own Pawn Rush ultimate runs the sword is put away - F and E dim and the controls
            // are the ultimate's keys. The column is as wide as the wider of the two sets, so nothing moves when it starts.
            var ultKeys = ult && settings.Has(SwordFeature.RushUlt) ? SwordFightSkills.RushUltKeys(piece) : null;
            bool ultRun = ultKeys != null && ultKeys.Length > 0 && alive && sk != null && sk.RushUltOn;
            if (ultKeys != null)
                foreach (var row in ultKeys)
                {
                    float icon = UltKeyIconWidth(row.key, rowH, s);
                    keysWidth = Mathf.Max(keysWidth, icon + (icon > 0f ? 9f * s : 0f) + Measure(bodyStyle, Loc.T(row.text), text));
                }
            float kx = Mathf.Round(w - 24f * s - keysWidth);
            float lastSlot = Mathf.Round(kx - 28f * s - 76f * s);   // the slot next to the controls: E, or F for the pawn
            var dockColour = GUI.color;

            // F
            if (ultRun) GUI.color = new Color(dockColour.r, dockColour.g, dockColour.b, dockColour.a * 0.42f);
            float fLeft = sk != null ? sk.Cooldown : 0f, fTotal = sk != null ? sk.CooldownTotal : 0f;
            var fLook = !alive ? SlotLook.Out : fLeft > 0f ? SlotLook.Cooling : SlotLook.Ready;
            float fBar = fLeft > 0f && fTotal > 0f ? 1f - fLeft / fTotal : 1f;
            Slot(new Rect(pawn ? lastSlot : Mathf.Round(lastSlot - (ult ? 196f : 98f) * s), top, Px(76, s), Px(76, s)), pawn ? null : SkillIcon(piece, false, team), piece, team,
                 useKey, fLook, fLeft, fBar, HudGold,
                 pawn ? Loc.T("첫 두 걸음") : Loc.T(SwordFightSkills.Name(piece)), s, pulse);

            // E: quiet while standing, flashing once a fall starts (the moment it can be used)
            if (!pawn)
            {
                float eLeft = sk != null ? sk.EdgeCooldown : 0f, eTotal = sk != null ? sk.EdgeCooldownTotal : 0f;
                bool now = sk != null && sk.EdgeCondition && sk.EdgeStage == SfEdge.None;
                var eLook = !alive ? SlotLook.Out : eLeft > 0f ? SlotLook.Cooling : now ? SlotLook.Now : SlotLook.Quiet;
                float eBar = eLeft > 0f && eTotal > 0f ? 1f - eLeft / eTotal : 1f;
                // JY-sword-rework (Unlocks): E opens with the clock - locked until then, with the time left (0 in Classic).
                float eLock = EdgeLockLeft();
                if (alive && eLock > 0f) { eLook = SlotLook.Locked; eLeft = eLock; }
                Slot(new Rect(lastSlot, top, Px(76, s), Px(76, s)), SkillIcon(piece, true, team), piece, team,
                     edgeKey, eLook, eLeft, eBar,
                     eLook == SlotLook.Quiet ? new Color(HudGold.r, HudGold.g, HudGold.b, .55f) : eLook == SlotLook.Now ? HudGoldText : HudGold,
                     Loc.T(SwordFightSkills.EdgeName(piece)), s, pulse);
                GUI.color = dockColour;
                if (ult) DrawUltSlot(new Rect(Mathf.Round(lastSlot - 98f * s), top, Px(76, s), Px(76, s)), me, piece, team, alive, s, pulse);
            }

            // The controls to the skills' right: a drawn mouse and drawn keys (user 12-05: no "좌클릭" written, no "·").
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alive ? 1f : 0.35f);
            float ky = Mathf.Round(h - 144f * s);
            var textColour = new Color(243 / 255f, 235 / 255f, 221 / 255f, .85f);
            if (ultRun)
            {
                // R1039: the ultimate's keys, its words gold (the canvas's A안)
                foreach (var row in ultKeys)
                {
                    float end = DrawUltKeyIcon(row.key, kx, ky, rowH, s);
                    Lit(new Rect(end > kx ? end + 9f * s : kx, ky, 200f * s, rowH), Loc.T(row.text), bodyStyle, text, HudGoldText, TextAnchor.MiddleLeft);
                    ky += rowH + 6f * s;
                }
                GUI.color = old;
                DrawWayBack(w, h, full, me);
                return;
            }
            var mouse = Baked("mouse", () => MouseTex(s));
            Image(new Rect(kx + (rowH - mouse.width) / 2f, ky + 1f * s, mouse.width, mouse.height), mouse, 0f, 0.6f);
            Image(new Rect(kx + (rowH - mouse.width) / 2f, ky, mouse.width, mouse.height), mouse);
            Lit(new Rect(kx + rowH + 9f * s, ky, 200f * s, rowH), mouseLine, bodyStyle, text, textColour, TextAnchor.MiddleLeft);
            if (charge)
            {
                // R1114: the right button held - the drawn mouse with its right button gold and the hold's marks over it;
                // while this player charges the row is lit gold.
                ky += rowH + 6f * s;
                var held = Baked("mouse-hold", () => MouseTex(s, true, true));
                float mx = kx + (rowH - held.width) / 2f, my = ky + rowH - held.height;
                Image(new Rect(mx, my + 1f * s, held.width, held.height), held, 0f, 0.6f);
                Image(new Rect(mx, my, held.width, held.height), held, alive && me.ChargeLit ? 0.75f + 0.25f * pulse : 1f);
                Lit(new Rect(kx + rowH + 9f * s, ky, 200f * s, rowH), chargeLine, bodyStyle, text,
                    alive && me.ChargeLit ? HudGoldText : textColour, TextAnchor.MiddleLeft);
            }
            GUI.color = old;

            DrawWayBack(w, h, full, me);
        }

        /// <summary>A drawn key with its bound name ("F", or "Shift" when rebound - then the key grows); returns its right edge.</summary>
        float DrawKey(float x, float y, string key, float s)
        {
            int kh = Px(26, s), ends = Mathf.CeilToInt(8f * s) + 1;
            var r = new Rect(x, y, KeyWidth(key, s), kh);
            Sliced(r, Baked("key", () => KeyCapTex(2 * ends + 4, kh, s)), ends);
            Words(new Rect(r.x, r.y - 1.5f * s, r.width, r.height), key, bodyStyle, Mathf.RoundToInt(12f * s), HudIvory);
            return r.xMax;
        }

        float KeyWidth(string key, float s) => Mathf.Round(Mathf.Max(Px(26, s), Measure(bodyStyle, key, 12f * s) + 14f * s));

        // ---------------------------------------------------------------- R1039: the ultimate's keys in the control column

        string moveCaps;
        int moveCapsVersion = -1;

        /// <summary>The four move keys as bound ("WASD", or the rebound ones), made again only when the settings change.</summary>
        string MoveCaps()
        {
            if (moveCaps == null || moveCapsVersion != GameSettings.Version)
            {
                moveCapsVersion = GameSettings.Version;
                moveCaps = GameSettings.KeyCap(GameKey.Forward) + GameSettings.KeyCap(GameKey.Left)
                         + GameSettings.KeyCap(GameKey.Back) + GameSettings.KeyCap(GameKey.Right);
            }
            return moveCaps;
        }

        float UltKeyIconWidth(SwordFightSkills.UltKey key, float rowH, float s) => key switch
        {
            SwordFightSkills.UltKey.LeftClick or SwordFightSkills.UltKey.RightClick => rowH,
            SwordFightSkills.UltKey.Move => Mathf.Max(rowH, KeyWidth(MoveCaps(), s)),
            SwordFightSkills.UltKey.Jump => Mathf.Max(rowH, KeyWidth(GameSettings.KeyCap(GameKey.Jump), s)),
            _ => 0f,
        };

        /// <summary>A row's drawn mouse (left or right button gold) or key; returns its right edge (x itself for none).</summary>
        float DrawUltKeyIcon(SwordFightSkills.UltKey key, float x, float y, float rowH, float s)
        {
            switch (key)
            {
                case SwordFightSkills.UltKey.LeftClick:
                case SwordFightSkills.UltKey.RightClick:
                    bool right = key == SwordFightSkills.UltKey.RightClick;
                    var mouse = right ? Baked("mouse-right", () => MouseTex(s, true)) : Baked("mouse", () => MouseTex(s));
                    Image(new Rect(x + (rowH - mouse.width) / 2f, y + 1f * s, mouse.width, mouse.height), mouse, 0f, 0.6f);
                    Image(new Rect(x + (rowH - mouse.width) / 2f, y, mouse.width, mouse.height), mouse);
                    return x + rowH;
                case SwordFightSkills.UltKey.Move: return Mathf.Max(x + rowH, DrawKey(x, y, MoveCaps(), s));
                case SwordFightSkills.UltKey.Jump: return Mathf.Max(x + rowH, DrawKey(x, y, GameSettings.KeyCap(GameKey.Jump), s));
                default: return x;
            }
        }

        void Slot(Rect r, Texture2D icon, PieceKind piece, int team, string key, SlotLook look, float left, float bar, Color barColour,
                  string name, float s, float pulse)
        {
            int size = (int)r.width, pad = Px(28, s);
            Texture2D ring;
            float ringAlpha = 1f;
            switch (look)
            {
                case SlotLook.Ready:
                    ring = Baked("ring-ready", () => Ring(size, pad, 10f * s, Mathf.Max(1f, 1.5f * s), HudGold, 16f * s, new Color(233 / 255f, 196 / 255f, 106 / 255f, .55f)));
                    break;
                case SlotLook.Now:
                    ring = Baked("ring-now", () => Ring(size, pad, 10f * s, Mathf.Max(1f, 2f * s), HudGoldText, 20f * s, new Color(1f, 233 / 255f, 184 / 255f, .8f)));
                    ringAlpha = pulse;
                    break;
                default:
                    ring = Baked("ring-dim", () => Ring(size, pad, 10f * s, Mathf.Max(1f, s), new Color(217 / 255f, 174 / 255f, 98 / 255f, .45f), 0f, Color.clear));
                    break;
            }
            Image(new Rect(r.x - pad, r.y - pad, size + 2 * pad, size + 2 * pad), ring, 1f, ringAlpha);
            float bright = look == SlotLook.Cooling ? 0.42f : look == SlotLook.Out || look == SlotLook.Locked ? 0.32f : 1f;
            if (icon != null) Image(r, icon, bright);
            else
            {
                // The pawn's F has no icon: its piece on a dark square.
                Image(r, Baked("slot-blank", () => Rounded(size, size, 10f * s, new Color(30 / 255f, 24 / 255f, 18 / 255f, .9f), HudLine, Mathf.Max(1f, s))), bright);
                Icon(new Rect(r.x + r.width * .2f, r.y + r.height * .2f, r.width * .6f, r.height * .6f), ChessIcon(piece, team), bright);
            }
            // JY-sword-rework: a slot the clock has not opened: "잠김" and the time until it opens, no seconds, no bar.
            if (look == SlotLook.Locked) { LockedFace(r, left, s); left = 0f; bar = 0f; }
            if (left > 0f) Lit(r, left.ToString("0.0"), displayStyle, 26f * s, HudIvory, TextAnchor.MiddleCenter, 2f);

            // The key on the corner.
            bool on = look == SlotLook.Ready || look == SlotLook.Now;
            int ch = Px(22, s), cends = Mathf.CeilToInt(6f * s) + 1;
            float cw = Mathf.Max(ch, Measure(bodyStyle, key, 12f * s) + 10f * s);
            var cap = new Rect(r.x - Mathf.Round(7f * s), r.y - Mathf.Round(7f * s), Mathf.Round(cw), ch);
            Sliced(cap, Baked(on ? "cap-on" : "cap-off", () => on
                ? Rounded(cends * 2 + 4, ch, 6f * s, HudGold, HudGold, 0f)
                : Rounded(cends * 2 + 4, ch, 6f * s, new Color(40 / 255f, 32 / 255f, 24 / 255f, .95f), HudLine, Mathf.Max(1f, s))), cends);
            Words(cap, key, bodyStyle, Mathf.RoundToInt(12f * s), on ? HudDark : HudIvory);

            // The bar and the name under it.
            var barRect = new Rect(r.x, r.y + 82f * s, r.width, Mathf.Max(1f, 3f * s));
            Fill(barRect, new Color(217 / 255f, 174 / 255f, 98 / 255f, .22f));
            Fill(new Rect(barRect.x, barRect.y, barRect.width * Mathf.Clamp01(bar), barRect.height), barColour);
            Lit(new Rect(r.center.x - 70f * s, r.y + 89f * s, 140f * s, 18f * s), name, bodyStyle, 13f * s, HudIvory, TextAnchor.MiddleCenter);
        }

        /// <summary>While out: "2.8초 뒤 돌아옵니다", a bar, and what comes back (the same piece, R640) with the cooldowns
        /// still running.</summary>
        void DrawWayBack(float w, float h, float s, SwordFightPawn me)
        {
            if (me.Alive) return;
            var info = view.Find(me.Id);
            float left = info.HasValue ? Mathf.Max(0f, LeftFor(info.Value)) : me.RespawnSeconds;
            float y = Mathf.Round(h - 250f * s), cx = w * 0.5f;
            Lit(new Rect(cx - 300f * s, y, 600f * s, 30f * s), Loc.F("{0:0.0}초 뒤 돌아옵니다", left), displayStyle, 26f * s, HudGoldText, TextAnchor.MiddleCenter, 2f);
            float total = Mathf.Max(0.1f, (float)settings.RespawnDelay);
            var bar = new Rect(cx - 110f * s, y + 35f * s, 220f * s, Mathf.Max(1f, 3f * s));
            Fill(bar, new Color(217 / 255f, 174 / 255f, 98 / 255f, .25f));
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(1f - left / total), bar.height), HudGold);
            string piece = Loc.T(ChessPieces.Name(me.Pawn.Piece));
            string line = EndsInConsonant(piece) ? Loc.F("{0}으로 돌아옵니다. 재사용 대기시간은 그대로 흐릅니다", piece) : Loc.F("{0}로 돌아옵니다. 재사용 대기시간은 그대로 흐릅니다", piece);
            Lit(new Rect(cx - 300f * s, y + 42f * s, 600f * s, 18f * s), line, bodyStyle, 11f * s, new Color(243 / 255f, 235 / 255f, 221 / 255f, .8f), TextAnchor.MiddleCenter);
        }

        /// <summary>Korean's 으로 after a final consonant other than ㄹ (퀸으로, 나이트로, 룩으로); 로 otherwise.</summary>
        static bool EndsInConsonant(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return false;
            int final = (c - 0xAC00) % 28;
            return final != 0 && final != 8;
        }
    }
}

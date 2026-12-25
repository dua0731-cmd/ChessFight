using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace ChessFight.Game
{
    // The settings screen's still background (R77, design sample "체스판 배경"):
    // a maple and walnut chessboard lying away into the dark under a warm lamp,
    // a mahogany frame with a brass line, a large black king on the right edge,
    // an ivory knight bottom left and a soft-focus queen, rook and pawns behind.
    // Drawn once in code and kept. R1167 (the user 2026-12-24, after a picture of the
    // lobby's hall in its place: "롤백 시키고 난 이 기존 설정창 배경에서 약간만 업그레이드 할 부분을 원해"):
    // the same picture, finer. Drawn at twice the size, so its edges stay sharp on a
    // large screen; the pieces are lit as round, turned wood instead of flat shapes with a
    // line round them; the knight has its face; wood grain in place of stripes on the
    // squares, soft shadows and a faint mirror of the pieces in the varnish; the three far
    // pieces stand in the middle of a square.
    public static class SettingsBackdrop
    {
        // The picture is laid out in 1280 x 720 and drawn Fine times as large.
        const int W = 1280, H = 720, Fine = 2;
        static Texture2D cached;
        static Task<Color32[]> drawing;

        // Drawing takes a moment, so it runs on worker threads from the
        // start of the game (GameSettings.Load) and is ready long before Esc.
        public static void Prewarm()
        {
            if (cached == null && drawing == null) drawing = Task.Run(() => Build());
        }

        // The picture, or null while it is still being drawn.
        public static Texture2D TryGet()
        {
            if (cached != null) return cached;
            Prewarm();
            if (!drawing.IsCompleted) return null;
            if (drawing.IsFaulted)
            {
                Debug.LogException(drawing.Exception);
                drawing = null;
                return null;
            }
            cached = new Texture2D(W * Fine, H * Fine, TextureFormat.RGBA32, false)
            {
                name = "Settings Backdrop", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            cached.SetPixels32(drawing.Result);
            cached.Apply(false, true);
            drawing = null;
            return cached;
        }

        // ---------- shapes in a piece's own 100 × 200 box ----------

        // Where a level line crosses the shape: pairs of from and to.
        interface IShape { void Spans(float y, List<Vector2> into); }

        sealed class Circle : IShape
        {
            readonly float cx, cy, r;
            public Circle(float x, float y, float radius) { cx = x; cy = y; r = radius; }
            public void Spans(float y, List<Vector2> into)
            {
                float d = r * r - (y - cy) * (y - cy);
                if (d <= 0f) return;
                d = Mathf.Sqrt(d);
                into.Add(new Vector2(cx - d, cx + d));
            }
        }

        sealed class Box : IShape
        {
            readonly float x0, y0, x1, y1, r;
            public Box(float x, float y, float w, float h, float radius) { x0 = x; y0 = y; x1 = x + w; y1 = y + h; r = radius; }
            public void Spans(float y, List<Vector2> into)
            {
                if (y <= y0 || y >= y1) return;
                float d = Mathf.Max(0f, Mathf.Max(y0 + r - y, y - (y1 - r)));
                float cut = r - Mathf.Sqrt(Mathf.Max(0f, r * r - d * d));
                into.Add(new Vector2(x0 + cut, x1 - cut));
            }
        }

        sealed class Poly : IShape
        {
            readonly Vector2[] v;
            public Poly(params Vector2[] points) { v = points; }
            public void Spans(float y, List<Vector2> into)
            {
                var cross = new List<float>(8);
                for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                    if ((v[i].y > y) != (v[j].y > y)) cross.Add((v[j].x - v[i].x) * (y - v[i].y) / (v[j].y - v[i].y) + v[i].x);
                cross.Sort();
                for (int i = 0; i + 1 < cross.Count; i += 2) into.Add(new Vector2(cross[i], cross[i + 1]));
            }
        }

        // A path from straight runs and quadratic curves: "L x y" or "Q cx cy x y".
        static List<Vector2> Trace(float x, float y, params float[][] steps)
        {
            var points = new List<Vector2> { new Vector2(x, y) };
            foreach (var s in steps)
            {
                if (s.Length == 2) { points.Add(new Vector2(s[0], s[1])); continue; }
                var a = points[points.Count - 1];
                var c = new Vector2(s[0], s[1]);
                var b = new Vector2(s[2], s[3]);
                for (int i = 1; i <= 14; i++)
                {
                    float t = i / 14f;
                    points.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * c + t * t * b);
                }
            }
            return points;
        }

        static Poly Path(float x, float y, params float[][] steps) => new Poly(Trace(x, y, steps).ToArray());

        static float[] L(float x, float y) => new[] { x, y };
        static float[] Q(float cx, float cy, float x, float y) => new[] { cx, cy, x, y };
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static IShape[] Bases => new IShape[] { new Box(18, 160, 64, 14, 5), new Box(12, 174, 76, 18, 6) };

        static IShape[] With(IShape[] top) { var list = new List<IShape>(top); list.AddRange(Bases); return list.ToArray(); }

        static IShape[] Pawn => With(new IShape[]
        {
            new Circle(50, 60, 20), new Box(34, 80, 32, 8, 3), Path(38, 88, L(62, 88), Q(61, 128, 72, 160), L(28, 160), Q(39, 128, 38, 88)),
        });

        static IShape[] Rook => With(new IShape[]
        {
            new Poly(V(26, 20), V(38, 20), V(38, 32), V(44, 32), V(44, 20), V(56, 20), V(56, 32), V(62, 32), V(62, 20), V(74, 20), V(74, 52), V(26, 52)),
            Path(32, 52, L(68, 52), Q(65, 118, 72, 160), L(28, 160), Q(35, 118, 32, 52)),
        });

        static IShape[] Queen => With(new IShape[]
        {
            new Circle(34, 28, 4), new Circle(50, 20, 4.5f), new Circle(66, 28, 4),
            new Poly(V(28, 54), V(34, 30), V(42, 46), V(50, 22), V(58, 46), V(66, 30), V(72, 54)),
            new Box(32, 54, 36, 8, 3), Path(36, 62, L(64, 62), Q(60, 118, 72, 160), L(28, 160), Q(40, 118, 36, 62)),
        });

        static IShape[] King => With(new IShape[]
        {
            new Box(45, 2, 10, 34, 2), new Box(35, 12, 30, 9, 2),
            Path(30, 42, Q(50, 30, 70, 42), L(66, 72), L(34, 72)),
            new Box(31, 72, 38, 8, 3), Path(36, 80, L(64, 80), Q(61, 126, 72, 160), L(28, 160), Q(39, 126, 36, 80)),
        });

        // Looking left: chest, throat, jaw, muzzle, brow, ear, and the crest of the neck down to the base.
        static IShape[] Knight => With(new IShape[]
        {
            Path(29, 160, Q(31, 138, 43, 121), Q(50, 111, 46, 104), Q(37, 113, 27, 114), Q(19, 113, 15, 105), Q(13, 97, 19, 88),
                 Q(27, 73, 35, 57), Q(38, 47, 41, 41), L(45, 24), Q(52, 31, 55, 41), Q(80, 50, 84, 92), Q(86, 130, 73, 160)),
        });

        // What is carved into a piece: a line of so many units' width, dark; or a dot.
        struct Cut { public Vector2[] Line; public float Wide, Dark; }

        static readonly Cut[] KnightCuts =
        {
            new Cut { Line = new[] { V(38, 64), V(39, 64) }, Wide = 3.1f, Dark = .92f },                                                   // eye
            new Cut { Line = Trace(33, 60, Q(38, 56, 44, 61)).ToArray(), Wide = 1.1f, Dark = .5f },                                         // brow
            new Cut { Line = new[] { V(19.5f, 97), V(20.5f, 96) }, Wide = 1.7f, Dark = .7f },                                               // nostril
            new Cut { Line = Trace(16, 106, Q(24, 107, 31, 102)).ToArray(), Wide = .9f, Dark = .6f },                                       // mouth
            new Cut { Line = Trace(46, 104, Q(56, 96, 55, 80)).ToArray(), Wide = 1.4f, Dark = .38f },                                       // cheek
            new Cut { Line = Trace(54, 46, Q(70, 62, 71, 98), Q(72, 130, 64, 156)).ToArray(), Wide = 1.3f, Dark = .5f },                    // mane
            new Cut { Line = Trace(63, 60, L(74, 57)).ToArray(), Wide = 1f, Dark = .4f },
            new Cut { Line = Trace(68, 76, L(80, 74)).ToArray(), Wide = 1f, Dark = .4f },
            new Cut { Line = Trace(71, 94, L(83, 94)).ToArray(), Wide = 1f, Dark = .4f },
            new Cut { Line = Trace(71, 113, L(83, 115)).ToArray(), Wide = 1f, Dark = .4f },
            new Cut { Line = Trace(69, 132, L(80, 136)).ToArray(), Wide = 1f, Dark = .4f },
        };

        static float ToLine(Vector2 p, Vector2[] line)
        {
            float best = float.MaxValue;
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 a = line[i - 1], ab = line[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                best = Mathf.Min(best, (p - a - ab * t).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }

        // ---------- materials ----------

        struct Material
        {
            public Color[] Stops; public float[] At;     // lit to dark
            public Color RimLeft, RimRight, Shine;
        }

        static Color Hex(int rgb, float a = 1f) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);

        static readonly Material Lacquer = new Material
        {
            Stops = new[] { Hex(0x9A683E), Hex(0x5A3820), Hex(0x25160C), Hex(0x0A0502) }, At = new[] { 0f, .30f, .68f, 1f },
            RimLeft = Hex(0xD9AE62, .18f), RimRight = Hex(0xFFD58A, .80f), Shine = Hex(0xFFE0B0, .55f),
        };

        static readonly Material Ivory = new Material
        {
            Stops = new[] { Hex(0xFFF8EA), Hex(0xEBCB98), Hex(0xA97C4C), Hex(0x4A2E1A) }, At = new[] { 0f, .34f, .72f, 1f },
            RimLeft = Hex(0xFFFFFF, .35f), RimRight = Hex(0xE8B878, .30f), Shine = Hex(0xFFFFFF, .35f),
        };

        static Color Ramp(Material m, float t)
        {
            t = Mathf.Clamp01(t);
            for (int i = 1; i < m.At.Length; i++)
                if (t <= m.At[i]) return Color.Lerp(m.Stops[i - 1], m.Stops[i], (t - m.At[i - 1]) / (m.At[i] - m.At[i - 1]));
            return m.Stops[m.Stops.Length - 1];
        }

        // ---------- the picture ----------

        // The lamp hangs at the upper left, before the pieces.
        static readonly Vector3 ToLamp = new Vector3(-.52f, -.52f, .68f).normalized, Halfway = (ToLamp + new Vector3(0f, 0f, 1f)).normalized;

        static Color32[] Build()
        {
            var pieces = new[]
            {
                new Stand(Pawn, Ivory, 400, 236, 70, 140, .5f, 2.5f),
                new Stand(Rook, Lacquer, 632, 226, 76, 152, .45f, 2.5f),
                new Stand(Pawn, Lacquer, 807, 240, 66, 132, .45f, 2.5f),
                new Stand(Queen, Ivory, 980, 218, 130, 260, .75f, 1.2f),
                new Stand(King, Lacquer, 1098, 170, 250, 500, 1f, 0f),
                new Stand(Knight, Ivory, -14, 300, 200, 400, 1f, 0f, KnightCuts),
            };
            // Half the machine at most: the game is starting meanwhile.
            var share = new ParallelOptions { MaxDegreeOfParallelism = Mathf.Max(1, Environment.ProcessorCount / 2) };
            Parallel.ForEach(pieces, share, piece => piece.Draw());

            var picture = new Color32[W * Fine * H * Fine];
            Parallel.For(0, H * Fine, share, row =>
            {
                var line = new Color[W * Fine];
                float y = (row + .5f) / Fine;
                for (int i = 0; i < line.Length; i++)
                {
                    float x = (i + .5f) / Fine;
                    var c = Board(Base(x, y), x, y);
                    // The far half of the board sinks into the dark.
                    if (y < 330f) c = Color.Lerp(c, Hex(0x120A05), .9f * (y < 66f ? 1f : 1f - (y - 66f) / 264f));
                    c = Halo(c, x, y, 1230, 380, 210, 260, new Color(1f, .77f, .43f), .14f);
                    c = Halo(c, x, y, 50, 520, 210, 220, new Color(1f, .86f, .63f), .10f);
                    line[i] = c;
                }
                foreach (var piece in pieces) piece.Shade(line, y);
                foreach (var piece in pieces) piece.Mirror(line, row);
                foreach (var piece in pieces) piece.Lay(line, row);
                for (int i = 0; i < line.Length; i++)
                {
                    // Vignette: edges darker, the middle left readable.
                    float x = (i + .5f) / Fine, dx = (x - W * .5f) / (W * .75f), dy = (y - H * .45f) / (H * .7f);
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    var c = Color.Lerp(line[i], Color.Lerp(Hex(0x0E0804), Hex(0x080402), d), Mathf.Lerp(.26f, .76f, d));
                    // A grain finer than a step of the screen's, or the dark shows bands.
                    float grain = (Speck(i, row) - .5f) * 1.6f;
                    // Screen rows run top down; a texture's rows bottom up.
                    picture[(H * Fine - 1 - row) * W * Fine + i] = new Color32(Byte(c.r, grain), Byte(c.g, grain), Byte(c.b, grain), 255);
                }
            });
            return picture;
        }

        static byte Byte(float value, float grain) => (byte)Mathf.Clamp(value * 255f + grain + .5f, 0f, 255f);

        static float Speck(int x, int y)
        {
            unchecked
            {
                uint n = (uint)x * 374761393u + (uint)y * 668265263u;
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 0xFFFF) / 65535f;
            }
        }

        // Smooth noise, 0..1.
        static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(Speck(ix, iy), Speck(ix + 1, iy), fx), Mathf.Lerp(Speck(ix, iy + 1), Speck(ix + 1, iy + 1), fx), fy);
        }

        static float Step(float from, float to, float x) { x = Mathf.Clamp01((x - from) / (to - from)); return x * x * (3f - 2f * x); }

        // Dark walnut, a warm lamp from the top left.
        static Color Base(float x, float y)
        {
            var c = Color.Lerp(Hex(0x24150B), Hex(0x0E0805), y / (H - 1f));
            float dx = (x - W * .18f) / (W * .7f), dy = y / (H * .6f);
            float lamp = .20f * (1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / .7f));
            return Color.Lerp(c, new Color(1f, .75f, .35f), lamp);
        }

        static Color Halo(Color under, float x, float y, float cx, float cy, float rx, float ry, Color c, float strength)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            if (Mathf.Abs(dx) >= 1f || Mathf.Abs(dy) >= 1f) return under;
            return Color.Lerp(under, c, strength * (1f - Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / .7f)));
        }

        // The board on a floor seen from above: z grows with distance, one square
        // 230 px wide at the bottom edge.
        const float Horizon = 250f, BoardMiddle = 640f, Near = 470f, Square = 230f;
        static readonly Color Maple = Hex(0xC9A77A), Walnut = Hex(0x5A3A22), Mahogany = Hex(0x4A1E10), Brass = Hex(0xD9AE62);

        static Color Board(Color under, float x, float y)
        {
            float d = y - Horizon;
            if (d <= 6f) return under;
            float z = Near / d, u = (x - BoardMiddle) / Square * z, au = Mathf.Abs(u);
            float px = z / Square / Fine;                       // a point of the picture, in squares, across
            float pz = z * z / Near / Fine;                     // and away from the eye
            float on = 1f - Step(4.3f - px, 4.3f + px, au);
            if (on <= 0f) return under;

            Color c;
            float inBrass = Step(4f - px, 4f + px, au) * (1f - Step(4.06f - px, 4.06f + px, au)), inFrame = Step(4.06f - px, 4.06f + px, au);
            {
                float across = u + 4f, away = z + .3f;
                int col = Mathf.FloorToInt(across), row = Mathf.FloorToInt(away);
                float fu = across - col, fz = away - row;
                // light or dark, soft over a point's width at the squares' edges
                float light = ((col + row) & 1) == 0 ? 1f : 0f;
                float eu = Mathf.Min(fu, 1f - fu), ez = Mathf.Min(fz, 1f - fz);
                float mixed = Mathf.Max(.5f - .5f * Mathf.Clamp01(eu / px), .5f - .5f * Mathf.Clamp01(ez / pz));
                light = Mathf.Lerp(light, 1f - light, mixed);
                c = Color.Lerp(Walnut, Maple, light);
                // Wood: long soft figure and fine pores along the board, each square a piece of its own, a little lighter or
                // darker; both fade where they get finer than the picture's points.
                float own = Speck(col * 7 + 3, row * 13 + 5), at = own * 40f;
                float bend = Noise(fu * 2.2f + at, away * .9f + at) * 1.3f;
                float figure = Noise((fu + bend * .16f) * 11f + at, away * .75f + at * 3f) - .5f;
                float pores = Noise(fu * 74f + at * 5f, away * 3.2f + at) - .5f;
                float grain = figure * .20f * (1f - Step(.03f, .09f, px)) + pores * .11f * (1f - Step(.004f, .014f, px)) + (own - .5f) * .10f;
                c = new Color(c.r * (1f + grain), c.g * (1f + grain * 1.1f), c.b * (1f + grain * 1.25f));
                // the seam between the squares
                float seam = Mathf.Max(1f - Step(0f, .010f + px, eu), 1f - Step(0f, .010f + pz, ez));
                c = Color.Lerp(c, Hex(0x1E1008), seam * .42f * (1f - Step(.01f, .05f, px)));
            }
            c = Color.Lerp(Color.Lerp(c, Brass, inBrass), Mahogany, inFrame);

            // The lamp's pool and the far squares darkening.
            float pu = u - 1.2f, pw = (z - 1.8f) * .8f;
            float pool = .24f * (1f - Step(0f, 2.6f, Mathf.Sqrt(pu * pu + pw * pw)));
            c = Color.Lerp(c, new Color(1f, .8f, .51f), pool);
            c *= .8f * Mathf.Lerp(.62f, 1f, Mathf.Clamp01((d - 20f) / 260f));
            return Color.Lerp(under, new Color(c.r, c.g, c.b, 1f), on * Mathf.Clamp01((d - 15f) / 120f));
        }

        // One piece: its layer (round body, light along its rim, carved lines), blurred when it stands far back, and
        // its shadow and mirror on the board.
        sealed class Stand
        {
            readonly IShape[] shapes;
            readonly Material m;
            readonly Cut[] cuts;
            readonly float left, top, w, h, opacity, blur;
            readonly int margin, wide, tall, fromX, fromY;
            Color[] layer;

            public Stand(IShape[] shapes, Material m, float left, float top, float w, float h, float opacity, float blur, Cut[] cuts = null)
            {
                this.shapes = shapes; this.m = m; this.cuts = cuts;
                this.left = left; this.top = top; this.w = w; this.h = h; this.opacity = opacity; this.blur = blur;
                margin = Mathf.CeilToInt((blur * 3f + 2f) * Fine);
                wide = Mathf.RoundToInt(w * Fine) + margin * 2;
                tall = Mathf.RoundToInt(h * Fine) + margin * 2;
                fromX = Mathf.RoundToInt(left * Fine) - margin;
                fromY = Mathf.RoundToInt(top * Fine) - margin;
            }

            float Foot => top + h * .96f;   // where it stands (192 of the 200)

            public void Draw()
            {
                const int Lines = 4;
                layer = new Color[wide * tall];
                float unit = 100f / (w * Fine);
                // How the piece runs, line by line: covered points, and its outline for the round shading.
                var cover = new float[wide * tall];
                float[] middle = new float[tall], half = new float[tall];
                var spans = new List<Vector2>();
                for (int row = 0; row < tall; row++)
                {
                    float least = float.MaxValue, most = float.MinValue;
                    for (int s = 0; s < Lines; s++)
                    {
                        spans.Clear();
                        float y = (row - margin + (s + .5f) / Lines) * unit;
                        foreach (var shape in shapes) shape.Spans(y, spans);
                        spans.Sort((a, b) => a.x.CompareTo(b.x));
                        float reached = float.MinValue;
                        foreach (var span in spans)
                        {
                            float a = Mathf.Max(span.x, reached), b = span.y;
                            if (b <= a) continue;
                            reached = b;
                            least = Mathf.Min(least, a);
                            most = Mathf.Max(most, b);
                            float pa = Mathf.Clamp(a / unit + margin, 0f, wide), pb = Mathf.Clamp(b / unit + margin, 0f, wide);
                            for (int x = (int)pa; x < wide && x < pb; x++)
                                cover[row * wide + x] += (Mathf.Min(pb, x + 1f) - Mathf.Max(pa, x)) / Lines;
                        }
                    }
                    if (most < least) { middle[row] = 50f; half[row] = 0f; continue; }
                    middle[row] = (least + most) / 2f;
                    half[row] = (most - least) / 2f;
                }
                // The outline eased over a couple of units: collars and feet get rounded shoulders.
                int ease = Mathf.Max(1, Mathf.RoundToInt(1.3f / unit));
                float[] softMiddle = Ease(middle, ease), softHalf = Ease(Ease(half, ease), ease);
                // A carved head has no turned collars: its light runs over the whole of it, or the jaw's end shows as a band.
                int wideEase = Mathf.RoundToInt(11f / unit);
                float[] headMiddle = cuts == null ? null : Ease(Ease(middle, wideEase), wideEase), headHalf = cuts == null ? null : Ease(Ease(half, wideEase), wideEase);

                for (int row = 0; row < tall; row++)
                {
                    int above = Mathf.Max(0, row - 1), under = Mathf.Min(tall - 1, row + 1);
                    float slope = (softHalf[under] - softHalf[above]) / Mathf.Max(1, under - above) / unit;   // wider below: it looks up
                    slope = Mathf.Clamp(slope, -1.6f, 1.6f);
                    float y = (row - margin + .5f) * unit;
                    bool head = cuts != null && y < 159f;
                    if (head) slope = 0f;
                    float mid = head ? headMiddle[row] : softMiddle[row], reach = Mathf.Max(1f, head ? headHalf[row] : Mathf.Max(half[row], softHalf[row]));
                    for (int i = 0; i < wide; i++)
                    {
                        float a = Mathf.Min(1f, cover[row * wide + i]);
                        if (a <= 0f) continue;
                        float x = (i - margin + .5f) * unit;
                        float t = Mathf.Clamp((x - mid) / reach, -.985f, .985f);
                        if (head) t *= .86f;   // carved, not turned: flatter
                        var n = new Vector3(t, -slope * .62f, Mathf.Sqrt(1f - t * t)).normalized;
                        float lit = Mathf.Max(0f, Vector3.Dot(n, ToLamp)), shine = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, Halfway)), 38f);
                        var c = Ramp(m, 1.02f - lit * .98f + (y - 60f) * .0011f);
                        c = Color.Lerp(c, m.Shine, shine * m.Shine.a);
                        c = Color.Lerp(c, m.RimRight, Step(.84f, .985f, t) * m.RimRight.a * (.55f + .45f * Mathf.Clamp01(1f - slope)));
                        c = Color.Lerp(c, m.RimLeft, Step(.80f, .985f, -t) * m.RimLeft.a);
                        if (cuts != null)
                        {
                            var p = new Vector2(x, y);
                            foreach (var cut in cuts)
                            {
                                float d = ToLine(p, cut.Line);
                                if (d < cut.Wide * 1.6f) c = Color.Lerp(c, Hex(0x2C1A0E), cut.Dark * (1f - Step(cut.Wide * .55f, cut.Wide * 1.2f, d)));
                                // the far lip of the cut catches the lamp
                                float lip = ToLine(p - new Vector2(1f, 1f) * cut.Wide * .9f, cut.Line);
                                if (d >= cut.Wide && lip < cut.Wide) c = Color.Lerp(c, m.Stops[0], .22f * (1f - lip / cut.Wide));
                            }
                        }
                        layer[row * wide + i] = new Color(c.r, c.g, c.b, a);
                    }
                }
                if (blur > 0f) BoxBlur(layer, wide, tall, Mathf.RoundToInt(blur * 1.5f * Fine));
            }

            static float[] Ease(float[] from, int by)
            {
                var to = new float[from.Length];
                for (int i = 0; i < from.Length; i++)
                {
                    float sum = 0f;
                    int n = 0;
                    for (int k = Mathf.Max(0, i - by); k <= Mathf.Min(from.Length - 1, i + by); k++) { sum += from[k]; n++; }
                    to[i] = sum / n;
                }
                return to;
            }

            // On the board: a dark edge right under the foot, and the long soft shadow away from the lamp.
            public void Shade(Color[] line, float y)
            {
                float middle = left + w / 2f, foot = Foot - h * .012f;
                float cy = (y - foot) / (h * .040f), sy = (y - foot + h * .012f) / (h * .075f);
                if (Mathf.Abs(cy) >= 1f && Mathf.Abs(sy) >= 1f) return;
                for (int i = Mathf.Max(0, (int)((left - w * .4f) * Fine)); i < Mathf.Min(line.Length, (int)((left + w * 2.1f) * Fine)); i++)
                {
                    float x = (i + .5f) / Fine;
                    float cx = (x - middle) / (w * .47f), sx = (x - middle - w * .42f) / (w * .95f);
                    float close = 1f - Step(.45f, 1f, Mathf.Sqrt(cx * cx + cy * cy)), far = 1f - Step(0f, 1f, Mathf.Sqrt(sx * sx + sy * sy));
                    float dark = 1f - (1f - .62f * close) * (1f - .46f * far);
                    if (dark > 0f) line[i] = Color.Lerp(line[i], Hex(0x080402), dark * opacity);
                }
            }

            // In the varnish: the piece upside down from its foot, faint and gone within a third of its height.
            public void Mirror(Color[] line, int row)
            {
                float down = (row + .5f) / Fine - Foot, gone = h * .34f;
                if (down <= 0f || down >= gone) return;
                int from = Mathf.RoundToInt((Foot - down) * Fine) - fromY;
                if (from < 0 || from >= tall) return;
                float fade = 1f - down / gone;
                float strength = .17f * fade * fade * opacity;
                int soft = 1 + (int)(down * .05f * Fine);
                for (int i = 0; i < wide; i++)
                {
                    int at = fromX + i;
                    if (at < 0 || at >= line.Length) continue;
                    Color sum = Color.clear;
                    float all = 0f;
                    for (int k = -2; k <= 2; k++)
                    {
                        int x = i + k * soft;
                        if (x < 0 || x >= wide) continue;
                        var c = layer[from * wide + x];
                        sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, 0f);
                        all += c.a;
                    }
                    if (all <= 0f) continue;
                    line[at] = Color.Lerp(line[at], new Color(sum.r / all, sum.g / all, sum.b / all, 1f), strength * all / 5f);
                }
            }

            public void Lay(Color[] line, int row)
            {
                int from = row - fromY;
                if (from < 0 || from >= tall) return;
                for (int i = 0; i < wide; i++)
                {
                    int at = fromX + i;
                    if (at < 0 || at >= line.Length) continue;
                    var c = layer[from * wide + i];
                    if (c.a <= 0f) continue;
                    // A far piece sinks into the dark; the board does not show through it.
                    var seen = Color.Lerp(Hex(0x120A05), new Color(c.r, c.g, c.b, 1f), opacity);
                    line[at] = Color.Lerp(line[at], seen, Mathf.Clamp01(c.a));
                }
            }
        }

        // Two passes of a box blur, premultiplied so edges fade instead of darkening. The sums run along, so its width costs nothing.
        static void BoxBlur(Color[] layer, int w, int h, int r)
        {
            if (r <= 0) return;
            for (int i = 0; i < layer.Length; i++) { var c = layer[i]; layer[i] = new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a); }
            var line = new Color[Mathf.Max(w, h)];
            void Run(int start, int step, int count)
            {
                Color sum = Color.clear;
                for (int k = 0; k < Mathf.Min(r, count); k++) sum += layer[start + k * step];
                for (int k = 0; k < count; k++)
                {
                    if (k + r < count) sum += layer[start + (k + r) * step];
                    if (k - r - 1 >= 0) sum -= layer[start + (k - r - 1) * step];
                    line[k] = sum / (r * 2 + 1);
                }
                for (int k = 0; k < count; k++) layer[start + k * step] = line[k];
            }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < h; y++) Run(y * w, 1, w);
                for (int x = 0; x < w; x++) Run(x, w, h);
            }
            for (int i = 0; i < layer.Length; i++)
            {
                var c = layer[i];
                layer[i] = c.a > .001f ? new Color(c.r / c.a, c.g / c.a, c.b / c.a, c.a) : Color.clear;
            }
        }
    }
}

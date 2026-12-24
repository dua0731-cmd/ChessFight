using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // How the lobby's block gets from the bottom right to the top centre and back (the user 2026-12-23, of the plain slide it had: "매칭 시작
    // 누르고 가운데로 UI가 이동 하는 장면이 마음에 안들어 업그레이드 시켜 봐"). The block does not slide: it shuts into its medallion, the medallion
    // flies there like a tossed coin, is stamped down, and the block opens out of it. Behind it in 폰 러쉬 a racing flag's ribbon that ripples
    // and falls to pieces. In 소드 파이트 it hops up a stair of small chessboards, and those it has passed break up and drop, as the pieces do
    // in that mode (the user, the same day, of the two blades' sweeps, star and sparks there were: "RPG같은 느낌이라 우리 게임에 약간
    // 안어울려"; then of large plain squares and clouds of dust: "그래픽이 혼자 덜 떨어져 폰 러쉬가 어떻게 하는 지 보고 그 토대로"): the same
    // small chequers, colours, ripple, rings and gold as the ribbon's. NetworkHudView.StationMove.cs moves the block itself
    // (its place, how far it is open); this layer over the page draws what flies, by the same beats.
    public sealed class StationFlight : VisualElement
    {
        // Seconds since the press: the block begins to shut, is shut and its medallion leaves, lands, the block is open, its buttons are
        // there, the last spark is gone.
        public readonly struct Beats
        {
            public readonly float Fold, Lift, Land, Open, Row, Over;
            public Beats(float fold, float lift, float land, float open, float row, float over) { Fold = fold; Lift = lift; Land = land; Open = open; Row = row; Over = over; }
        }

        // Up: after the start's show has run over the block (StartNet, SwordCut). Back: at once, and quicker.
        public static readonly Beats Up = new Beats(.36f, .54f, .94f, 1.18f, 1.26f, 1.6f), Back = new Beats(0f, .14f, .46f, .66f, .7f, 1.05f);
        // 소드 파이트's hops take a little longer than the coin's throw.
        static readonly Beats UpHops = new Beats(.36f, .54f, 1.06f, 1.28f, 1.36f, 1.7f), BackHops = new Beats(0f, .14f, .54f, .74f, .78f, 1.1f);

        public static Beats Of(bool sword, bool up) => sword ? (up ? UpHops : BackHops) : up ? Up : Back;

        // What the block is doing just now, in this layer's pixels.
        public struct Moment
        {
            public bool Sword, Up;
            public float Time;
            // Where the medallion left, where it lands, its radius in the card.
            public Vector2 From, To;
            public float Radius;
            // The block's box, and where its two edges are while it shuts or opens.
            public Rect Box;
            public float Left, Right;
        }

        const float RingShare = .365f / .475f;   // the medallion in its ring (LobbyArt.ModeEmblem)
        const float Lean = -7f, Cell = 13f;
        const int Rows = 3, Steps = 56, Shards = 26;
        static readonly Color Cream = new Color32(255, 246, 214, 255), Gold = new Color32(240, 196, 104, 255), Brown = new Color32(48, 26, 12, 255),
                              Steel = new Color32(206, 210, 218, 255), Iron = new Color32(52, 54, 60, 255);
        // 소드 파이트: how many hops, the steps to a hop, how high it hops; a step's chequers, their size, how thick it is, how far it leans.
        const int Hops = 3, Treads = 4, Files = 6, Ranks = 3;
        const float HopHigh = 46f, FileWide = 16f, RankDeep = 11f, TreadThick = 6f, TreadLean = 4f;

        readonly VisualElement glow, coin;
        readonly SearchRing ring;
        readonly SlantPlate.Shapes shapes = new SlantPlate.Shapes();
        readonly List<Vector2> piece = new List<Vector2>();
        readonly Vector2[] way = new Vector2[Steps + 1];
        readonly float[] run = new float[Steps + 1];
        Moment now;
        Beats beat;
        Vector2 middle, ground;
        float radius, turn, tilt, height;
        bool picture, sword;

        public StationFlight()
        {
            pickingMode = PickingMode.Ignore;
            LobbyArt.Fill(this);
            style.display = DisplayStyle.None;
            glow = Part(MenuArt.RadialTexture());
            coin = Part(null);
            Add(ring = new SearchRing());
            generateVisualContent += Draw;
        }

        VisualElement Part(Texture2D texture)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            if (texture != null) e.style.backgroundImage = new StyleBackground(texture);
            Add(e);
            return e;
        }

        public void Away() { if (style.display != DisplayStyle.None) style.display = DisplayStyle.None; }

        public void Show(in Moment moment)
        {
            now = moment;
            beat = Of(now.Sword, now.Up);
            if (now.Time < beat.Fold) { Away(); return; }
            style.display = DisplayStyle.Flex;
            if (!picture || sword != now.Sword)
            {
                picture = true;
                sword = now.Sword;
                var medal = Resources.Load<Texture2D>("Menu/ModeIcon_" + (sword ? "SwordFight" : "PawnRush"));
                coin.style.backgroundImage = medal != null ? new StyleBackground(medal) : new StyleBackground(StyleKeyword.None);
            }
            Lay();
            Coin();
            MarkDirtyRepaint();
        }

        // ---------- the way ----------

        // Up along the right side, clear of the pieces and their names, then across into the middle; the way back is the same one.
        void Lay()
        {
            Vector2 low = now.Up ? now.From : now.To, high = now.Up ? now.To : now.From, d = high - low;
            // (from the seal at the card's left end it swings out to the right, over the card and its buttons)
            Vector2 a = low + new Vector2(110f, d.y * .5f), b = high + new Vector2(-d.x * .62f, d.y * .02f);
            for (int i = 0; i <= Steps; i++)
            {
                float u = now.Up ? i / (float)Steps : 1f - i / (float)Steps, v = 1f - u;
                way[i] = v * v * v * low + 3f * v * v * u * a + 3f * v * u * u * b + u * u * u * high;
                run[i] = i == 0 ? 0f : run[i - 1] + Vector2.Distance(way[i], way[i - 1]);
            }
        }

        float Length => run[Steps];

        // The middle of the way at a share of its length, and which way it goes there.
        Vector2 At(float share, out Vector2 along)
        {
            float far = Mathf.Clamp01(share) * Length;
            int i = 1;
            while (i < Steps && run[i] < far) i++;
            along = (way[i] - way[i - 1]).normalized;
            return Vector2.Lerp(way[i - 1], way[i], run[i] > run[i - 1] ? (far - run[i - 1]) / (run[i] - run[i - 1]) : 0f);
        }

        // How far the coin is: it gathers speed and still has it when it lands.
        // (hopping, it goes evenly)
        float Eased(float q) { q = Mathf.Clamp01(q); return sword ? q : q * q * (2.2f - 1.2f * q); }
        float Gone(float t) => Eased((t - beat.Lift) / (beat.Land - beat.Lift));

        // When it went by a share of the way.
        float Passed(float share)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 9; i++) { float m = (lo + hi) * .5f; if (Eased(m) < share) lo = m; else hi = m; }
            return Mathf.Lerp(beat.Lift, beat.Land, hi);
        }

        // ---------- the coin ----------

        void Coin()
        {
            float t = now.Time, fold = Mathf.SmoothStep(0f, 1f, (t - beat.Fold) / (beat.Lift - beat.Fold)), q = Mathf.Clamp01((t - beat.Lift) / (beat.Land - beat.Lift)),
                  landed = t - beat.Land, big = now.Up ? 1.22f : 1.14f, stamp = now.Up ? 1.42f : 1.3f;
            middle = At(Gone(t), out _);
            // It draws back a little before it leaves.
            if (t < beat.Lift) middle += new Vector2(0f, (now.Up ? 8f : -5f) * Mathf.Sin(Mathf.PI * fold));
            float size = t < beat.Lift ? Mathf.Lerp(1f, big, fold) : Mathf.Lerp(big, stamp, sword ? Mathf.Clamp01(q * Hops - Hops + 1f) : q) + (sword ? 0f : .3f * Mathf.Sin(Mathf.PI * q));
            float left = 1f;
            if (landed > 0f)
            {
                float x = Mathf.Clamp01(landed / .13f);
                size = Mathf.Lerp(stamp, 1f, 1f - (1f - x) * (1f - x) * (1f - x));
                if (x >= 1f) size -= .07f * Mathf.Exp(-(landed - .13f) * 16f) * Mathf.Sin((landed - .13f) * 38f);
                // The card's own is the same one under it by now.
                left = 1f - Mathf.Clamp01((landed - .4f) / .1f);
            }
            radius = now.Radius * RingShare * size;
            // Up it goes on from the turn the card's medallion made when the search began (ModeEmblem.Coin).
            turn = (now.Up ? Mathf.PI * Mathf.SmoothStep(0f, 1f, t / .55f) + 2f * Mathf.PI * Mathf.SmoothStep(0f, 1f, q) : Mathf.PI * Mathf.SmoothStep(0f, 1f, q));
            float face = Mathf.Max(.07f, Mathf.Abs(Mathf.Cos(turn)));
            tilt = Lean - 15f * Mathf.Sin(Mathf.PI * q);
            var give = Vector2.one;
            if (sword)
            {
                // Hop by hop: a little flat where it touches down, larger in the air as it comes nearer; in the last one it turns over like
                // the ribbon's coin.
                float hop = Mathf.Min(q * Hops, Hops - .0001f), part = hop - Mathf.Floor(hop), air = Mathf.Sin(Mathf.PI * part), soft = 0f;
                int which = (int)hop;
                bool last = which == Hops - 1;
                turn = now.Up ? Mathf.PI * Mathf.SmoothStep(0f, 1f, t / .55f) : 0f;
                tilt = Lean;
                ground = middle + new Vector2(0f, now.Radius * RingShare * big + 3f);
                height = 0f;
                if (t >= beat.Lift && landed < 0f)
                {
                    middle.y -= HopHigh * (last ? 1.25f : 1f) * air;
                    height = last ? Mathf.Clamp01(part * 3f) : air;
                    soft = Mathf.Lerp(-.1f, .05f, Mathf.Clamp01(air * 1.6f));
                    radius *= 1f + .14f * air;
                    if (last) { turn += 2f * Mathf.PI * Mathf.SmoothStep(0f, 1f, part); tilt -= 15f * air; }
                    else tilt += (which % 2 == 0 ? 12f : -12f) * air;
                }
                else if (t < beat.Lift) soft = -.1f * fold * fold;   // it crouches
                face = Mathf.Max(.07f, Mathf.Abs(Mathf.Cos(turn)));
                give = new Vector2(1f - soft * .8f, 1f + soft);
            }
            Put(coin, middle, radius);
            coin.style.scale = new Scale(new Vector3(face * give.x, give.y, 1f));
            coin.style.rotate = new Rotate(new Angle(tilt, AngleUnit.Degree));
            coin.style.opacity = left;
            // dark at the edge, as a face that turns from the light
            coin.style.unityBackgroundImageTintColor = Color.Lerp(new Color(.55f, .5f, .45f), Color.white, face);
            Put(ring, middle, radius / RingShare);
            ring.style.opacity = left;
            ring.style.scale = new Scale(new Vector3(give.x, give.y, 1f));
            ring.Set(sword, now.Up ? fold : 1f - fold, t);   // (the seal has none, R1169)
            float shine = (t < beat.Lift ? fold : 1f) * (landed > 0f ? Mathf.Exp(-landed * 9f) : 1f);
            Put(glow, middle, radius * 2.6f);
            glow.style.unityBackgroundImageTintColor = Fade(Gold, .5f * shine);
        }

        static void Put(VisualElement e, Vector2 at, float r)
        {
            e.style.left = at.x - r;
            e.style.top = at.y - r;
            e.style.width = e.style.height = r * 2f;
        }

        // ---------- what is drawn under it ----------

        void Draw(MeshGenerationContext context)
        {
            if (!picture || float.IsNaN(Length)) return;
            shapes.Clear();
            Edges();
            if (sword) Board(); else Ribbon();
            if (now.Time < beat.Land) Rim();
            else Stamp(now.Time - beat.Land);
            shapes.Send(context);
        }

        static Color Fade(Color c, float alpha) { c.a = Mathf.Clamp01(alpha); return c; }

        // A four-cornered piece, whichever way round it comes.
        void Quad(Color colour, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (colour.a <= .004f) return;
            piece.Clear();
            piece.Add(a); piece.Add(b); piece.Add(c); piece.Add(d);
            float area = 0f;
            for (int i = 0; i < 4; i++) area += piece[i].x * piece[(i + 1) & 3].y - piece[(i + 1) & 3].x * piece[i].y;
            if (area < 0f) piece.Reverse();
            shapes.Add(piece, colour);
        }

        // The two bright edges that shut the block, and open it.
        void Edges()
        {
            float t = now.Time;
            if (t > beat.Lift && t < beat.Land || t > beat.Open) return;
            float alpha = t <= beat.Lift ? Mathf.Clamp01((t - beat.Fold) / .05f) : 1f - Mathf.Pow((t - beat.Land) / (beat.Open - beat.Land), 4f);
            Edge(now.Left, -1f, alpha);
            Edge(now.Right, 1f, alpha);
        }

        void Edge(float x, float out_, float alpha)
        {
            // (clear of the block's ends it is not there yet)
            float past = Mathf.Max(now.Box.xMin - x, x - now.Box.xMax);
            alpha *= 1f - Mathf.Clamp01(past / 16f);
            float top = now.Box.yMin, foot = now.Box.yMax, half = SlantPlate.Lean * (foot - top) * .5f;
            Color hot = Cream, warm = Gold;
            void Band(float from, float to, Color c) =>
                Quad(c, new Vector2(x + half + from * out_, top), new Vector2(x + half + to * out_, top), new Vector2(x - half + to * out_, foot), new Vector2(x - half + from * out_, foot));
            for (int i = 0; i < 6; i++) Band(-6f * i - 6f, -6f * i, Fade(warm, alpha * .5f * (1f - i / 6f)));
            Band(0f, 7f, Fade(warm, alpha * .55f));
            Band(-1.6f, 1.6f, Fade(hot, alpha));
            if (!sword) return;
            // the board's files come along behind the line, and thin out
            const int ranks = 9, files = 5;
            const float file = 9f;
            Vector2 On(float rank, float f) { float v = rank / ranks; return new Vector2(x + half - 2f * half * v - (f * file + 2f) * out_, Mathf.Lerp(top, foot, v)); }
            for (int i = 0; i < ranks; i++)
                for (int j = 0; j < files; j++)
                {
                    float left = alpha * (1f - j / (float)files);
                    Quad(((i + j) & 1) == 0 ? Fade(Color.Lerp(Cream, Gold, j / 3f), .95f * left) : Fade(Brown, .7f * left), On(i, j), On(i, j + 1), On(i + 1, j + 1), On(i + 1, j));
                }
        }

        // 폰 러쉬: three rows of a racing flag's chequers, unrolled behind the coin; it ripples, and its chequers draw together and go.
        void Ribbon()
        {
            const float stay = .1f, draw = .3f;
            int columns = Mathf.FloorToInt(Length / Cell);
            for (int i = 0; i < columns; i++)
            {
                float age = now.Time - Passed((i + .5f) * Cell / Length);
                if (age <= 0f || age >= stay + draw + .05f) continue;
                float off = Mathf.SmoothStep(0f, 1f, (age - stay) / draw), size = Mathf.Min(1f, age / .04f) * (1f - off);
                // narrow at the coin, then its full width
                float wide = Mathf.Lerp(.55f, 1.1f, Mathf.Clamp01(age / .12f));
                Vector2 Node(int column, float row)
                {
                    var p = At(column * Cell / Length, out var along);
                    float wave = 7f * Mathf.Min(1f, age / .15f) * Mathf.Sin(column * .5f - now.Time * 24f);
                    return p + new Vector2(-along.y, along.x) * ((row - Rows * .5f) * Cell * wide + wave) + new Vector2(0f, 60f * off * off);
                }
                for (int j = 0; j < Rows; j++)
                {
                    Vector2 a = Node(i, j), b = Node(i + 1, j), c = Node(i + 1, j + 1), d = Node(i, j + 1), m = (a + b + c + d) * .25f;
                    var tone = ((i + j) & 1) == 0 ? Fade(Color.Lerp(Cream, Gold, age / .25f), .95f * (1f - off * .4f)) : Fade(Brown, .7f * (1f - off));
                    Quad(tone, m + (a - m) * size, m + (b - m) * size, m + (c - m) * size, m + (d - m) * size);
                }
            }
        }

        // 소드 파이트: the stair it hops up. Each step is a small chessboard whose chequers pop up just before it (as the net's do, StartNet),
        // ripple and light up where it touches down, and break off and drop when it has gone by. The last hop leaps off the stair, clear of
        // the card that opens.
        void Board()
        {
            int all = Hops * Treads, steps = all - Treads;
            var under = new Vector2(0f, now.Radius * RingShare * (now.Up ? 1.22f : 1.14f) + 3f);
            // the higher ones first: the lower stand before them
            for (int n = 0; n <= steps; n++)
            {
                int i = now.Up ? steps - n : n;
                float share = i / (float)all, passed = Passed(share);
                if (now.Time < passed - .2f || now.Time > passed + .75f) continue;
                Tread(At(share, out _) + under, passed, i, all, under);
            }
            if (now.Time > beat.Fold + .08f && height < 1f) Shade(ground, radius * (.9f - .3f * height), .5f * (1f - height * .75f) * Mathf.Clamp01((now.Time - beat.Fold - .08f) / .08f));
            for (int k = 0; k < Hops; k++) Touch(At(k / (float)Hops, out _) + under, now.Time - Passed(k / (float)Hops), k);
        }

        void Tread(Vector2 at, float passed, int step, int all, Vector2 under)
        {
            for (int j = 0; j < Ranks; j++)
                for (int i = 0; i < Files; i++)
                {
                    float side = i - (Files - 1) * .5f, age = now.Time - (passed - .19f + Mathf.Abs(side) * .014f);
                    if (age <= 0f) continue;
                    float pop = Mathf.Min(1f, age / .11f), off = Mathf.Max(0f, now.Time - passed - .09f - .17f * Loose(step * 31 + i, j + 5)) / .38f;
                    if (off >= 1f) continue;
                    pop = 1f - (1f - pop) * (1f - pop) * (1f - pop);
                    var m = at + new Vector2(side * FileWide - (j - (Ranks - 1) * .5f) * TreadLean, (j - (Ranks - 1) * .5f) * RankDeep);
                    // every touch-down runs through the steps about it
                    float lit = 0f;
                    for (int k = 0; k < Hops; k++)
                    {
                        float share = k / (float)Hops, far = Vector2.Distance(m, At(share, out _) + under), wave = now.Time - Passed(share) - far / 850f;
                        if (wave <= 0f || wave > .5f) continue;
                        float near = Mathf.Exp(-far / 130f);
                        m.y += 13f * near * Mathf.Exp(-wave * 8f) * Mathf.Sin(wave * 26f);
                        lit = Mathf.Max(lit, near * Mathf.Exp(-wave * 9f));
                    }
                    m += new Vector2((Loose(step * 31 + i, j + 9) - .5f) * 44f + side * 5f, 0f) * off + new Vector2(0f, 150f * off * off);
                    float size = pop * (1f - off * off), spin = (Loose(step * 17 + i, j + 2) - .5f) * 260f * off, flat = Mathf.Lerp(1f, Mathf.Abs(Mathf.Cos(off * 9f + i)), Mathf.Min(1f, off * 4f));
                    Vector2 right = Turn(spin) * (FileWide * .5f * size), along = Turn(spin + 90f), down = along * (RankDeep * .5f * size * flat) - Turn(spin) * (TreadLean * .5f * size), thick = along * (TreadThick * size);
                    Vector2 a = m - right - down, b = m + right - down, c = m + right + down, d = m - right + down;
                    bool light = ((i + j + step) & 1) == 0;
                    var tone = light ? Color.Lerp(Color.Lerp(Cream, Gold, (age - .05f) / .3f), Color.white, lit) : Color.Lerp(Brown, Gold, lit * .55f);
                    float alpha = (light ? .96f : .8f) * (1f - off * .5f);
                    if (j == Ranks - 1 || off > 0f)
                    {
                        Quad(Fade(Color.Lerp(tone, Color.black, light ? .42f : .5f), alpha), d, c, c + thick, d + thick);
                        // the edge catches the light
                        if (off <= 0f) Quad(Fade(Cream, .85f), d - along * .8f, c - along * .8f, c + along * .5f, d + along * .5f);
                    }
                    Quad(Fade(tone, alpha), a, b, c, d);
                }
        }

        // The coin's shadow on the step, soft at its edge.
        void Shade(Vector2 at, float wide, float dark)
        {
            const int around = 24, soft = 5;
            for (int k = 1; k <= soft; k++)
            {
                float r = wide * k / soft;
                for (int i = 0; i < around; i += 2)
                {
                    Vector2 On(int n) { var u = Turn(360f * n / around) * r; return at + new Vector2(u.x, u.y * .34f); }
                    Quad(Fade(Brown, dark / soft * 1.6f), at, On(i), On(i + 1), On(i + 2));
                }
            }
        }

        // Where it touches down: the stamp's rings, lying on the step, and a few chequers thrown up.
        void Touch(Vector2 at, float age, int seed)
        {
            if (age <= 0f || age >= .5f) return;
            for (int k = 0; k < 2; k++)
            {
                float x = Mathf.Clamp01((age - k * .05f) / .3f);
                if (x > 0f && x < 1f) Ring(at, 16f + (k == 0 ? 66f : 40f) * (1f - (1f - x) * (1f - x)), (k == 0 ? 6f : 3f) * (1f - x), .36f, Fade(k == 0 ? Gold : Cream, .85f * (1f - x)));
            }
            const int chips = 9;
            for (int i = 0; i < chips; i++)
            {
                float a = Loose(seed * 13 + i, 11), b = Loose(seed * 13 + i, 12), x = age / (.28f + .2f * b);
                if (x >= 1f) continue;
                float u = (i + a) / chips * 2f - 1f;
                Chip(at + new Vector2(u * (24f + 190f * age), -(150f + 130f * b) * age + 620f * age * age), 3f + 3f * a, x, 300f * (a - .5f) * age * 3f, age, i);
            }
        }

        void Ring(Vector2 at, float r, float thick, float flat, Color colour)
        {
            const int around = 48;
            for (int i = 0; i < around; i++)
            {
                Vector2 u = Turn(360f * i / around), v = Turn(360f * (i + 1f) / around);
                u.y *= flat; v.y *= flat;
                Quad(colour, at + u * r, at + v * r, at + v * (r + thick), at + u * (r + thick));
            }
        }

        // One of the thrown chequers: it turns over as it flies.
        void Chip(Vector2 p, float size, float x, float spin, float age, int i)
        {
            Vector2 e = Turn(spin) * (size * (1f - x * x)), f = new Vector2(-e.y, e.x) * (.55f + .45f * Mathf.Abs(Mathf.Cos(age * 16f + i)));
            Quad(Fade(i % 3 == 0 ? Brown : i % 3 == 1 ? Cream : Gold, 1f - x * x), p - e - f, p + e - f, p + e + f, p - e + f);
        }

        // The coin's edge, seen as it turns.
        void Rim()
        {
            float across = Mathf.Sin(turn) * radius * .13f;
            if (Mathf.Abs(across) < .4f) return;
            float lean = tilt * Mathf.Deg2Rad, face = Mathf.Max(.07f, Mathf.Abs(Mathf.Cos(turn))) * .94f, r = radius * .94f;
            Vector2 right = new Vector2(Mathf.Cos(lean), Mathf.Sin(lean)), down = new Vector2(-right.y, right.x);
            const int around = 28;
            for (int k = 3; k >= 1; k--)
            {
                var c = middle + right * (across * k / 3f);
                var tone = Color.Lerp(sword ? Iron : new Color32(122, 74, 24, 255), sword ? Steel : Gold, k == 3 ? .55f : .1f);
                for (int i = 0; i < around; i += 2)
                {
                    Vector2 On(int n) { float a = 2f * Mathf.PI * n / around; return c + right * (Mathf.Cos(a) * r * face) + down * (Mathf.Sin(a) * r); }
                    Quad(tone, c, On(i), On(i + 1), On(i + 2));
                }
            }
        }

        // It is stamped down: a ring goes out, and chequers fly.
        void Stamp(float age)
        {
            float force = now.Up ? 1f : .55f;
            for (int k = 0; k < 2; k++)
            {
                float x = Mathf.Clamp01((age - k * .06f) / (.34f + k * .08f));
                if (x <= 0f || x >= 1f) continue;
                Ring(now.To, now.Radius * .8f + (k == 0 ? 120f : 74f) * force * (1f - (1f - x) * (1f - x)), (k == 0 ? 7f : 3f) * (1f - x), 1f, Fade(k == 0 ? Gold : Cream, .8f * (1f - x)));
            }
            int count = now.Up ? Shards : Shards / 2;
            for (int i = 0; i < count; i++)
            {
                float a = Loose(i, 1), b = Loose(i, 2), c = Loose(i, 3), life = .34f + .3f * b, x = age / life;
                if (x >= 1f) continue;
                float speed = (190f + 330f * c) * force;
                var p = now.To + Turn(360f * (i + a) / count) * (now.Radius * .8f + speed * (1f - Mathf.Exp(-age * 5.5f)) / 5.5f) + new Vector2(0f, 300f * age * age);
                Chip(p, 4f + 4.5f * b, x, 360f * (a - .5f) * 2.4f * age + 90f * c, age, i);
            }
        }

        static Vector2 Turn(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        // The same every time: nothing here is by chance.
        static float Loose(int i, int n) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + n * 78.233f) * 43758.5453f, 1f);
    }
}

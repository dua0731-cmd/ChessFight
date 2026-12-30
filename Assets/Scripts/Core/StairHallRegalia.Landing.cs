using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The landing's wall and podium as something that belongs there (R1191; the user, 12-25: "샹들리에 구간 중간에 벽을 쳐서
    // 왼쪽으로 돌아서 샹들리에 구간을 통과하게 만든 것은 좋으나, 벽의 존재가 맵의 컨셉에 적합하도록 보여야 해. 벽이 어떤 컨셉으로
    // 있는건지 외관상 어색하지 않아야 하는거야"): the flower-decked balustrade before the queen's statue. The guests come up
    // the grand stair, stand before her crest, and walk round her flowers to the spiral.
    //
    //   the wall     a planter on the grand stair's gilt balusters, a pier with her urn of roses either side of the crest,
    //                a pier with a crown lantern at either end (the west one marks where the way turns)
    //   the crest    before the statue (x 0): dark red marble with her crown, under a curved gable
    //   the podium   a raised flower bed in the same mouldings, roses round its rim, the fallen chandelier in it
    //   the floor    a border of black marble and gold along the landing's edges and round the statue
    //
    // The two blocks a pawn meets are StairHallVault.Podium and Wall as before; this is drawn on them, at most 10 cm out.
    public static partial class StairHallRegalia
    {
        const double L = StairHallVault.LandingFloor, PierX = 5.62, PierInner = 1.76, PierHalf = .39;

        // How high the bed's body stands: the collider's top.
        const double Bed = StairHallVault.ParapetHeight;

        static readonly double[] Plinth = { 0.0, 0, .07, 0, .07, .2, .055, .235, .05, .3, .015, .36, -.01, .4, -.03, .47, -.09, .5 };
        static readonly double[] Trough =
            { -.09, 1.2, -.02, 1.2, .015, 1.225, .015, 1.27, -.03, 1.3, -.035, 1.47, .0, 1.5, .04, 1.55, .075, 1.6, .08, 1.68, .05, Bed, -.07, Bed, -.07, 1.55 };
        static readonly double[] TroughBead = { -.033, 1.335, -.012, 1.345, -.004, 1.362, -.012, 1.38, -.033, 1.39 };

        public static List<Part> Landing(bool near)
        {
            var s = new Set();
            var stone = s.New("Landing parapet", Kind.Stone);
            var gold = s.New("Landing parapet gilding", Kind.Gold);
            var dark = s.New("Landing parapet panels", Kind.Porphyry);
            var globe = s.New("Landing parapet lanterns", Kind.Globe);
            var leaf = s.New("Landing flowers leaves", Kind.Leaf);
            var hedge = near ? s.New("Landing flowers shade", Kind.Hedge) : leaf;   // what shows between the leaves; far off there are none
            var rose = s.New("Landing flowers red", Kind.Rose);
            var blush = s.New("Landing flowers pale", Kind.Blush);
            var random = new Random(1191);
            double[] w = StairHallVault.Wall, p = StairHallVault.Podium;
            double z = (w[2] + w[3]) * .5;
            TheWall(stone, gold, dark, globe, w, z, near);
            ThePodium(stone, gold, dark, new[] { p[0], p[1], p[2] + .1, p[3] }, near);

            // the beds: three on the wall, one round the podium's rim
            var beds = new List<double[]> { new[] { -PierX + PierHalf, -PierInner - PierHalf }, new[] { PierInner + PierHalf, PierX - PierHalf }, new[] { PierX + PierHalf, w[1] - .05 } };
            foreach (var b in beds) Flowers(hedge, leaf, rose, blush, new V3(b[0], L + Bed - .09, z), new V3(b[1], L + Bed - .09, z), .31, .4, random, near);
            double x0 = p[0] + .3, x1 = p[1] - .3, z0 = p[2] + .45, z1 = p[3] - .3, y = L + Bed - .09;
            Flowers(hedge, leaf, rose, blush, new V3(x0, y, z1), new V3(x0, y, z0 + .55), .27, .3, random, near);
            Flowers(hedge, leaf, rose, blush, new V3(x0 + .55, y, z0), new V3(x1, y, z0), .27, .3, random, near);
            Flowers(hedge, leaf, rose, blush, new V3(x1, y, z0), new V3(x1, y, z1), .27, .3, random, near);
            Flowers(hedge, leaf, rose, blush, new V3(x1, y, z1), new V3(x0, y, z1), .27, .3, random, near);
            Bedding(hedge, leaf, rose, blush, x0 + .12, x1 - .12, z0 + .12, z1 - .12, y, random, near);
            // garlands on the wall's two faces, between its piers
            for (int side = -1; side <= 1; side += 2)
                foreach (var b in new[] { beds[0], beds[1] })
                {
                    V3 a = new V3(b[0] - .02, L + 1.36, z + side * .335), c = new V3(b[1] + .02, L + 1.36, z + side * .335);
                    Garland(hedge, leaf, rose, blush, gold, a, (a + c) * .5 + Up * .02, new V3(0, 0, side), random, near);
                    Garland(hedge, leaf, rose, blush, gold, (a + c) * .5 + Up * .02, c, new V3(0, 0, side), random, near);
                }
            // the urns' roses
            foreach (int side in new[] { -1, 1 }) Bouquet(hedge, leaf, rose, blush, new V3(side * PierInner, L + 2.74, z), .4, random, near);
            // across the podium's corner, where two of its rows stop short of the stair's lantern
            Flowers(hedge, leaf, rose, blush, new V3(x0 + .7, y, z0 + .04), new V3(x0 + .04, y, z0 + .7), .24, .3, random, near);
            return s.Parts;
        }

        static List<Frame> Rectangle(double x0, double x1, double z0, double z1, double y)
        {
            V3 e = new V3(1, 0, 0), n = new V3(0, 0, 1);
            var way = new List<Frame>();
            HallMason.Corner(way, new V3(x1, y, z0), n * -1, e);
            HallMason.Corner(way, new V3(x1, y, z1), e, n);
            HallMason.Corner(way, new V3(x0, y, z1), n, e * -1);
            HallMason.Corner(way, new V3(x0, y, z0), e * -1, n * -1);
            return way;
        }

        static void TheWall(Part stone, Part gold, Part dark, Part globe, double[] w, double z, bool near)
        {
            V3 e = new V3(1, 0, 0), n = new V3(0, 0, 1);
            // the mouldings run from pier to pier and end inside them, or the west pier, the wall's end, would wear their bands across its panel
            foreach (var bay in new[] { new[] { -PierX, -PierInner }, new[] { -PierInner, PierInner }, new[] { PierInner, PierX }, new[] { PierX, w[1] + .5 } })
                for (int side = 0; side < 2; side++)
                {
                    V3 o = side == 0 ? n * -1 : n;
                    var run = new List<Frame>();
                    foreach (double x in new[] { bay[0] + .3, bay[1] - .3 }) run.Add(new Frame(new V3(x, L, w[2 + side]), o, Up));
                    HallMason.Sweep(stone, run, Plinth);
                    HallMason.Sweep(stone, run, Trough);
                    HallMason.Sweep(gold, run, TroughBead, false, 60);
                }
            double mid = (w[0] + w[1] + .2) * .5, half = (w[1] + .2 - w[0]) * .5;
            HallMason.Slab4(stone, new V3(mid, L + .5, z), e * (half - .09), n * .26, Up);
            HallMason.Slab4(stone, new V3(mid, L + 1.2, z), e * (half - .09), n * .26, Down);
            HallMason.Slab4(dark, new V3(mid, L + Bed - .14, z), e * (half - .07), n * .28, Up);   // earth, under the roses
            // the grand stair's balusters
            foreach (var bay in new[] { new[] { -PierX + PierHalf, -PierInner - PierHalf }, new[] { PierInner + PierHalf, PierX - PierHalf }, new[] { PierX + PierHalf, w[1] } })
            {
                int k = Math.Max(1, (int)Math.Round((bay[1] - bay[0]) / .31));
                for (int i = 0; i < k; i++)
                    HallMason.Lathe(gold, new V3(bay[0] + (bay[1] - bay[0]) * (i + .5) / k, L + .49, z), near
                        ? new[] { .08, 0, .08, .05, .045, .07, .04, .1, .06, .13, .085, .2, .09, .27, .075, .35, .045, .45, .035, .54, .05, .57, .05, .6, .035, .62, .04, .65, .08, .67, .08, .72 }
                        : new[] { .08, 0, .045, .08, .09, .25, .035, .52, .08, .72 }, near ? 9 : 5, 50);
            }
            // piers: a lantern on the outer two, an urn on the inner two
            foreach (double x in new[] { -PierX, -PierInner, PierInner, PierX })
            {
                var foot = new V3(x, L, z);
                bool outer = Math.Abs(x) > 3;
                // its foot is the wall's own plinth run on, three millimetres before it: a step of two centimetres was a black line down either side
                HallMason.Pier(stone, foot, e, Up, n, PierHalf, PierHalf, new[] { .033, 0, .033, .2, .018, .235, .013, .3, -.012, .35, -.02, .41, -.02, .5 }, 38, false);
                HallMason.Pier(stone, foot, e, Up, n, PierHalf, PierHalf, new[] { -.02, 1.46, .0, 1.49, .045, 1.55, .06, 1.6, .06, 1.78, .03, 1.82, -.02, 1.86 });
                HallMason.Pier(gold, foot, e, Up, n, PierHalf, PierHalf, new[] { -.03, 1.44, -.005, 1.45, -.005, 1.49, -.03, 1.5 }, 38, false);
                for (int side = 0; side < 4; side++)
                {
                    V3 o = side == 0 ? n * -1 : side == 1 ? n : side == 2 ? e * -1 : e, u = V3.Cross(Up, o);
                    var f = new Frame(foot + o * (PierHalf - .03), u, Up);
                    Setting(stone, Flat(foot + o * (PierHalf - .02), o), .02 - PierHalf, PierHalf - .02, .5, 1.46, -.24, .24, .54, 1.34);
                    HallMason.Slab4(dark, foot + o * (PierHalf - .014) + Up * .94, u * .2, Up * .36, o);
                    Border(gold, f, o, -.24, .24, .54, 1.34, .045, .03);
                    if (near) Roundel(gold, dark, foot + o * (PierHalf - .012) + Up * .94, o, u, Up, .1);
                }
                if (outer) CrownLantern(gold, globe, foot + Up * 1.85, e, n, 1.9, near);
                else
                {
                    // the queen's urn
                    HallMason.Pier(stone, foot + Up * 1.85, e, Up, n, .2, .2, new[] { 0.0, 0, 0, .07, -.03, .09 });
                    HallMason.Lathe(stone, foot + Up * 1.94, e, Up, n, near
                        ? new[] { .12, 0, .13, .03, .07, .07, .055, .12, .08, .16, .2, .26, .27, .38, .285, .46, .26, .52, .25, .56, .3, .6, .33, .62, .33, .65, .27, .65, .25, .58 }
                        : new[] { .12, 0, .06, .1, .27, .38, .25, .56, .33, .64, .25, .6 }, near ? 18 : 9);
                    HallMason.Ring(gold, foot + Up * (1.94 + .43), e, Up, n, .284, .022, near ? 18 : 9, 5);
                    HallMason.Ring(gold, foot + Up * (1.94 + .12), e, Up, n, .06, .02, near ? 12 : 6, 4);
                    if (near)
                        for (int i = 0; i < 10; i++)
                        {
                            double a = Math.PI * i / 5;
                            V3 o = e * Math.Cos(a) + n * Math.Sin(a);
                            Leaf(gold, foot + Up * 2.1 + o * .1, o, V3.Cross(Up, o), .22, .05, .1);
                        }
                }
            }
            // the crest, the same from both sides
            double c = PierInner - PierHalf;
            HallMason.Slab4(stone, new V3(0, L + Bed - .012, z), e * c, n * .3, Up);   // it stands on a coping, not in the trough
            var gable = new List<double> { -c + .02, 0, c - .02, 0, c - .02, .1 };
            for (int i = 0; i <= 5; i++) { double a = Math.PI * .5 * i / 5; gable.Add(c - .02 - .42 * Math.Sin(a)); gable.Add(.52 - .42 * Math.Cos(a)); }
            for (int i = 1; i <= 7; i++) { double a = Math.PI * i / 14; gable.Add((c - .44) * Math.Cos(a)); gable.Add(.52 + .5 * Math.Sin(a)); }
            for (int i = 1; i < 7; i++) { double a = Math.PI * .5 + Math.PI * i / 14; gable.Add((c - .44) * Math.Cos(a)); gable.Add(.52 + .5 * Math.Sin(a)); }
            for (int i = 5; i >= 0; i--) { double a = Math.PI * .5 * i / 5; gable.Add(-(c - .02 - .42 * Math.Sin(a))); gable.Add(.52 - .42 * Math.Cos(a)); }
            gable.Add(-c + .02); gable.Add(.1);
            var outline = Clean(gable);
            for (int side = -1; side <= 1; side += 2)
            {
                V3 o = n * side, u = V3.Cross(Up, o);
                var f = new Frame(new V3(0, L + Bed - .02, z), u, Up);
                HallMason.Plate(stone, f, o, outline, .24, .03);
                // a gilt moulding along the gable's edge
                var edge = new List<Frame>();
                for (int i = 2; i < outline.Length / 2; i++)
                {
                    V3 q = f[outline[i * 2] * .94, outline[i * 2 + 1] * .94 + .0] + o * .24, a = Next(outline, i, -1, f), b = Next(outline, i, 1, f), t = (b - a).Unit;
                    edge.Add(new Frame(q, o, V3.Cross(o, t) * (V3.Dot(V3.Cross(o, t), q - f[0, .3]) < 0 ? -1 : 1)));
                }
                HallMason.Sweep(gold, edge, new[] { 0.0, -.03, .025, -.02, .032, 0, .025, .02, 0, .03 }, false, 70);
                Crown(gold, dark, new Frame(new V3(0, L + Bed + .43, z) + o * .24, u, Up), o, .34, near);
                // sprays of gilt leaves either side of it
                for (int k = -1; k <= 1; k += 2)
                    for (int i = 0; i < 5; i++)
                    {
                        double t = .47 + i * .125;
                        V3 at = f[k * t, .16 + .05 * Math.Sin(i * .8)] + o * .245, d = (u * k + Up * (.55 - .09 * i)).Unit;
                        Leaf(gold, at, o, V3.Cross(d, o), d, .2, .05, .05, near);
                    }
                // below it the red marble in a gilt frame, a roundel either side
                Setting(stone, Flat(new V3(0, L, z) + o * .27, o), -c - .06, c + .06, .49, 1.21, -c + .1, c - .1, .56, 1.14);
                HallMason.Slab4(dark, new V3(0, L + .85, z) + o * .276, u * (c - .13), Up * .26, o);
                Border(gold, new Frame(new V3(0, L, z) + o * .27, u, Up), o, -c + .1, c - .1, .56, 1.14, .05, .035);
                for (int k = -1; k <= 1; k++) Roundel(gold, dark, new V3(0, L + .85, z) + o * .28 + u * (k * .82), o, u, Up, k == 0 ? .2 : .13);
            }
        }

        // An outline without points on each other.
        static double[] Clean(List<double> line)
        {
            var r = new List<double>();
            for (int i = 0; i < line.Count; i += 2)
            {
                int m = r.Count;
                if (m >= 2 && Math.Abs(r[m - 2] - line[i]) + Math.Abs(r[m - 1] - line[i + 1]) < 1e-4) continue;
                r.Add(line[i]); r.Add(line[i + 1]);
            }
            return r.ToArray();
        }

        static V3 Next(double[] line, int i, int step, Frame f)
        {
            int m = line.Length / 2, j = Math.Max(1, Math.Min(m - 1, i + step));
            return f[line[j * 2], line[j * 2 + 1]];
        }

        // Her crown on a disc of dark red marble, `r` the disc.
        static void Crown(Part gold, Part dark, Frame f, V3 o, double r, bool near)
        {
            HallMason.Lathe(dark, f.At, f.U, o, f.V, new[] { r, 0, r * .97, .02, 0, .035 }, near ? 24 : 12, 20);
            HallMason.Lathe(gold, f.At, f.U, o, f.V, HallMason.Arc(r, 0, .035, .05, 0, 180, 5), near ? 24 : 12, 80);
            double k = r * .62;
            var band = new Frame(f.At + o * .03, f.U, f.V);
            HallMason.Plate(gold, band, o, new[] { -k * .8, -k * .62, k * .8, -k * .62, k * .86, -k * .34, -k * .86, -k * .34 }, .05, .01);
            HallMason.Plate(gold, band, o, CrownPoints(k), .04, .008);
            for (int i = 0; i < 9; i += 2) HallMason.Ball(gold, band[k * CrownX[i], k * (CrownY[i] + .1)] + o * .03, k * .12, near ? 8 : 5, near ? 5 : 3);
        }

        // Her crown over its band, `k` half its width: five points, the middle one the highest.
        static readonly double[] CrownX = { 1.12, .62, .56, .22, 0, -.22, -.56, -.62, -1.12 }, CrownY = { .42, -.02, .62, .06, .8, .06, .62, -.02, .42 };

        static double[] CrownPoints(double k)
        {
            var points = new List<double> { -k * .86, -k * .28, k * .86, -k * .28 };
            for (int i = 0; i < 9; i++) { points.Add(k * CrownX[i]); points.Add(k * CrownY[i]); }
            return points.ToArray();
        }

        // A leaf like the capitals', growing along `d` from a face that looks to `o`; near by it has a back, for who walks past it.
        static void Leaf(Part p, V3 at, V3 o, V3 t, V3 d, double high, double wide, double curl, bool back)
        {
            const int n = 4;
            var g = new V3[n + 1, 3];
            for (int i = 0; i <= n; i++)
            {
                double k = i / (double)n, w = wide * Math.Sin(Math.PI * (.12 + .88 * k));
                if (i == n) w = .002;
                V3 c = at + d * (high * k) + o * (.006 + curl * k * k);
                g[i, 0] = c - t * w; g[i, 1] = c + o * .014; g[i, 2] = c + t * w;
            }
            p.Sheet(g, _ => o);
            if (back) p.Sheet(g, _ => o * -1);
        }

        // The podium: the wall's plinth and trough round it, red marble panels between.
        static void ThePodium(Part stone, Part gold, Part dark, double[] r, bool near)
        {
            V3 e = new V3(1, 0, 0), n = new V3(0, 0, 1);
            var round = Rectangle(r[0], r[1], r[2], r[3], L);
            HallMason.Sweep(stone, round, Plinth, true);
            HallMason.Sweep(stone, round, Trough, true);
            HallMason.Sweep(gold, round, TroughBead, true, 60);
            double cx = (r[0] + r[1]) * .5, cz = (r[2] + r[3]) * .5, hx = (r[1] - r[0]) * .5, hz = (r[3] - r[2]) * .5;
            HallMason.Slab4(stone, new V3(cx, L + Bed - .15, cz), e * (hx - .07), n * (hz - .07), Up);   // a centimetre under the stair's newel it meets
            for (int side = 0; side < 4; side++)
            {
                V3 o = side == 0 ? n * -1 : side == 1 ? e : side == 2 ? n : e * -1, u = V3.Cross(Up, o);
                double half = side % 2 == 0 ? hx : hz, deep = side % 2 == 0 ? hz : hx;
                V3 face = new V3(cx, L, cz) + o * (deep - .09);
                const int m = 3;
                double step = (2 * half - .6) / m;
                for (int i = 0; i < m; i++)
                {
                    double from = .3 - half + step * i, a = from + .16, b = from + step - .16, mid = (a + b) * .5;
                    Setting(stone, Flat(face, o), i == 0 ? .09 - half : from, i == m - 1 ? half - .09 : from + step, .49, 1.22, a, b, .57, 1.13);
                    HallMason.Slab4(dark, face + u * mid + Up * .85 + o * .006, u * ((b - a) * .5), Up * .25, o);
                    Border(gold, new Frame(face, u, Up), o, a, b, .57, 1.13, .05, .035);
                    if (near) Roundel(gold, dark, face + u * mid + Up * .85 + o * .01, o, u, Up, .16);
                    // a gilt rosette on the stone between two panels
                    if (near && i > 0) Roundel(gold, dark, face + u * (a - .16) + Up * .85, o, u, Up, .07);
                }
            }
        }

        // ------------------------------------------------------------------ the flowers

        static V3 Any(Random random)
        {
            double y = random.NextDouble() * 2 - 1, a = random.NextDouble() * 2 * Math.PI, q = Math.Sqrt(1 - y * y);
            return new V3(q * Math.Cos(a), y, q * Math.Sin(a));
        }

        // A bed of roses from a to b: a dark mound `half` either side and `high`, leaves and roses all over it.
        static void Flowers(Part hedge, Part leaf, Part rose, Part blush, V3 a, V3 b, double half, double high, Random random, bool near)
        {
            V3 along = (b - a).Unit, side = V3.Cross(Up, along);
            double length = (b - a).Length;
            int n = Math.Max(3, (int)Math.Round(length / (near ? .2 : .5)));
            const int m = 6;
            var g = new V3[n + 1, m + 1];
            for (int i = 0; i <= n; i++)
            {
                double end = Math.Min(1, Math.Min(i, n - i) * .45 + .55);
                for (int j = 0; j <= m; j++)
                {
                    double f = Math.PI * j / m, bump = 1 + .22 * (random.NextDouble() - .5);
                    g[i, j] = a + along * (length * i / n) + side * (-Math.Cos(f) * half * 1.12 * bump) + Up * (Math.Pow(Math.Sin(f), .8) * high * .8 * bump * end - (j == 0 || j == m ? .02 : 0));
                }
            }
            int first = hedge.Normals.Count;
            hedge.Sheet(g, q => q - (a + along * V3.Dot(q - a, along)) + Up * .1);
            if (!near) Ruffle(hedge, first, random);
            int blooms = (int)(length * (near ? 21 : 13)), leaves = near ? (int)(length * 110) : 0;
            for (int i = 0; i < blooms + leaves; i++)
            {
                bool flower = i < blooms;
                // the leaves evenly over it, the roses as they fall
                double u = !near ? length * (i + random.NextDouble()) / blooms : flower ? length * random.NextDouble() : length * (i - blooms + random.NextDouble()) / leaves;
                double f = Math.PI * (.04 + .92 * (flower ? random.NextDouble() : i * .618034 % 1));
                V3 o = (side * (-Math.Cos(f) * .9) + Up * Math.Sin(f)).Unit;
                V3 at = a + along * u + side * (-Math.Cos(f) * half * 1.1) + Up * (Math.Pow(Math.Sin(f), .8) * high * .8);
                if (flower) Rose(random.NextDouble() < .72 ? rose : blush, at + o * .035, (o + Any(random) * .35).Unit, .062 + .035 * random.NextDouble(), near);
                else Laid(leaf, at, o, .1 + .06 * random.NextDouble(), random);
            }
        }

        // A leaf lying on what looks to `o`, its tip a little up.
        static void Laid(Part leaf, V3 at, V3 o, double size, Random random)
        {
            V3 along = V3.Cross(o, Any(random)).Unit, n = (o + Any(random) * .45).Unit;
            Blade(leaf, at - along * (size * .4) + o * .008, (along + o * (.15 + .5 * random.NextDouble())).Unit, n, size, 1);
        }

        // What is drawn since `first` as if of many small leaves: every corner looks its own way.
        static void Ruffle(Part p, int first, Random random)
        {
            for (int i = first; i < p.Normals.Count; i++) p.Normals[i] = (p.Normals[i] + Any(random) * .85).Unit;
        }

        // The podium's bed: low green with pale roses in it, trodden down in its middle, where the chandelier lies.
        static void Bedding(Part hedge, Part leaf, Part rose, Part blush, double x0, double x1, double z0, double z1, double y, Random random, bool near)
        {
            int n = near ? 22 : 8, m = near ? 24 : 9;
            double cx = (x0 + x1) * .5, cz = (z0 + z1) * .5;
            Func<double, double, double> High = (x, z) =>
            {
                double r = Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                return .1 + .16 * Math.Min(1, Math.Max(0, (r - 1.1) / .9));
            };
            var g = new V3[n + 1, m + 1];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= m; j++)
                {
                    double x = x0 + (x1 - x0) * i / n, z = z0 + (z1 - z0) * j / m;
                    bool edge = i == 0 || i == n || j == 0 || j == m;   // tucked under the roses round it
                    g[i, j] = new V3(x, edge ? y : y + High(x, z) + .07 * random.NextDouble(), z);
                }
            int first = hedge.Normals.Count;
            hedge.Sheet(g, _ => Up);
            if (!near) Ruffle(hedge, first, random);
            for (int i = 0; i < (near ? 130 : 70); i++)
            {
                double x = x0 + (x1 - x0) * random.NextDouble(), z = z0 + (z1 - z0) * random.NextDouble(), h = High(x, z);
                if (h < .2 && i % 3 != 0) continue;   // few still stand under the wreck
                Rose(i % 4 == 0 ? rose : blush, new V3(x, y + h + .08, z), (Up + Any(random) * .4).Unit, .07 + .03 * random.NextDouble(), near);
            }
            // leaves, a row of them every 13 cm
            int nx = near ? (int)((x1 - x0) / .13) : 0, nz = (int)((z1 - z0) / .13);
            for (int i = 0; i < nx * nz; i++)
            {
                double x = x0 + (x1 - x0) * (i % nx + random.NextDouble()) / nx, z = z0 + (z1 - z0) * (i / nx + random.NextDouble()) / nz;
                Laid(leaf, new V3(x, y + High(x, z) + .055, z), (Up + Any(random) * .35).Unit, .13 + .07 * random.NextDouble(), random);
            }
        }

        // One rose opening towards `o`: five petals round a bud.
        static void Rose(Part p, V3 at, V3 o, double r, bool near)
        {
            V3 x = V3.Cross(o, Math.Abs(o.Y) < .9 ? HallMason.Y : HallMason.X).Unit, y = V3.Cross(o, x);
            if (!near) { HallMason.Gem(p, at, o, r * 1.15, r * .8, r * .3, 5); return; }
            HallMason.Lathe(p, at, x, o, y, new[] { r * .42, 0, r * .5, r * .42, r * .28, r * .78, 0, r * .7 }, 5, 40);
            for (int i = 0; i < 5; i++)
            {
                double a = 2 * Math.PI * i / 5, w = .74;
                Func<double, double, double, V3> P = (q, f, h) => at + (x * Math.Cos(f) + y * Math.Sin(f)) * (r * q) + o * (r * h);
                V3 a0 = P(.45, a - .5, 0), a1 = P(.45, a + .5, 0), b0 = P(1.0, a - w, .3), b1 = P(1.0, a + w, .3), c = P(1.28, a, .52), up = (o * 1.4 + x * Math.Cos(a) + y * Math.Sin(a)).Unit;
                p.Tri(p.Point(a0, up), p.Point(b0, up), p.Point(c, up));
                p.Tri(p.Point(a0, up), p.Point(c, up), p.Point(a1, up));
                p.Tri(p.Point(a1, up), p.Point(c, up), p.Point(b1, up));
            }
        }

        // A leaf: a folded blade, seen from both sides or only from where `n` looks.
        static void Blade(Part p, V3 at, V3 d, V3 n, double size, int sides = 2)
        {
            V3 t = V3.Cross(d, n).Unit;
            n = V3.Cross(t, d);
            V3 a = at - t * (size * .3) + d * (size * .5) + n * (size * .1), b = at + t * (size * .3) + d * (size * .5) + n * (size * .1), tip = at + d * size;
            for (int s = 1; s > 1 - 2 * sides; s -= 2)
            {
                V3 l = (n * s + t * .3).Unit, r = (n * s - t * .3).Unit;
                p.Tri(p.Point(at, l), p.Point(a, l), p.Point(tip, l));
                p.Tri(p.Point(at, r), p.Point(tip, r), p.Point(b, r));
            }
        }

        // A garland hung against a face that looks to `o`: leaves and roses along a slack rope, thicker in its middle.
        static void Garland(Part hedge, Part leaf, Part rose, Part blush, Part gold, V3 a, V3 b, V3 o, Random random, bool near)
        {
            var way = HallMason.Hanging(a, b, .3, near ? 12 : 6);
            var frames = HallMason.Along(way);
            int n = way.Count;
            var g = new V3[n, 6];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)(n - 1), r = .035 + .04 * Math.Sin(Math.PI * t);
                for (int j = 0; j < 6; j++)
                {
                    double f = 2 * Math.PI * (j % 5) / 5;
                    g[i, j] = way[i] + frames[i].U * (r * Math.Cos(f)) + frames[i].V * (r * Math.Sin(f));
                }
            }
            hedge.Sheet(g, q => { double best = 1e9; V3 c = way[0]; foreach (var w in way) { double d = (w - q).Length; if (d < best) { best = d; c = w; } } return q - c; });
            int count = near ? 46 : 9;
            for (int i = 0; i < count; i++)
            {
                double t = (i + random.NextDouble()) / count, r = .03 + .04 * Math.Sin(Math.PI * t);
                V3 at = a + (b - a) * t + Down * (4 * .3 * t * (1 - t)), away = (o * (.4 + random.NextDouble()) + Any(random)).Unit;
                if (V3.Dot(away, o) < 0) away = away - o * (2 * V3.Dot(away, o));
                if (!near || i % 4 == 0) Rose(i % 12 == 0 ? blush : rose, at + away * (r * .8), (away + o).Unit, .05 + .02 * Math.Sin(Math.PI * t), near);
                else Blade(leaf, at + away * (r * .8), (away - o * (.7 * V3.Dot(away, o)) + Down * .5).Unit, (o + Any(random) * .4).Unit, .1);
            }
            HallMason.Ball(gold, a + o * .04, .05, near ? 8 : 5, near ? 5 : 3);
            HallMason.Ball(gold, b + o * .04, .05, near ? 8 : 5, near ? 5 : 3);
        }

        // Roses in an urn: a ball of them over its rim.
        static void Bouquet(Part hedge, Part leaf, Part rose, Part blush, V3 c, double r, Random random, bool near)
        {
            HallMason.Lathe(hedge, c, HallMason.Arc(0, 0, r * .86, r * .8, -60, 90, 4), near ? 10 : 6, 80);
            int blooms = near ? 46 : 16, leaves = near ? 70 : 0;
            for (int i = 0; i < blooms + leaves; i++)
            {
                double y = -.45 + 1.4 * ((i % blooms + .5) / blooms), a = i * 2.39996;
                y = Math.Min(.99, y);
                double q = Math.Sqrt(1 - y * y);
                V3 o = new V3(q * Math.Cos(a), y, q * Math.Sin(a));
                if (i < blooms) Rose(i % 3 == 1 ? blush : rose, c + o * (r * .88), o, near ? .085 : .12, near);
                else Blade(leaf, c + o * (r * .84), (o + Any(random) * .7).Unit, (Any(random) + o * .5).Unit, .15);
            }
        }

        // ------------------------------------------------------------------ the floor

        const double Threshold = 299;                       // GrandStairHallBuilder.SpiralThreshold

        // A border inlaid along the landing's edges and rings round the statue, 7 mm over the marble (4 mm flickered from afar).
        public static List<Part> Inlay()
        {
            var s = new Set();
            var black = s.New("Landing inlay", Kind.Black);
            var gold = s.New("Landing inlay gilding", Kind.Brass);
            const double y = L + .007;
            // from the stair's west newel round the landing to the spiral's foot; the way south of the wall stays open
            var way = new[] { new V3(-9.2, y, 51.5), new V3(-13.5, y, 51.5), new V3(-13.5, y, 65.5), new V3(4.5, y, 65.5), new V3(4.5, y, 67.9), new V3(12.2, y, 67.9) };
            var east = new[] { new V3(13.5, y, 58.1), new V3(13.5, y, 63.0) };
            foreach (var line in new[] { way, east })
            {
                Strip(black, line, 0, .11);
                Strip(gold, line, .13, .02);
                Strip(gold, line, -.13, .02);
            }
            Strip(gold, way, .32, .04);
            // where the chessboard of the round way begins JY's hall has a gilt strip across it (_Foot of Hall3_Way.mat) that stayed black in the
            // game: a brass one on it from edge to edge, with sides, or one would look in under it
            for (double r = 26.39, b; r < 31; r = b)
            {
                b = Math.Min(31, r + .6);
                Func<double, double, double, V3> P = (along, q, up) =>
                {
                    double phi = Threshold + along / q * 180 / Math.PI;
                    return Polar(phi, q, Curving.Top(phi) + up);
                };
                const double from = -.012, to = .132, high = .007;
                gold.Quad(P(from, r, high), P(from, b, high), P(to, b, high), P(to, r, high), Up);
                gold.Quad(P(from, r, -.01), P(from, b, -.01), P(from, b, high), P(from, r, high), On(Threshold) * -1);
                gold.Quad(P(to, r, -.01), P(to, b, -.01), P(to, b, high), P(to, r, high), On(Threshold));
            }
            // the queen's circle: a black ring between two gold ones, sixteen rays out of it, short of the border's gold line
            var c = new V3(0, y, 63);
            Ringed(gold, c, 1.5, 1.54);
            Ringed(black, c, 1.54, 1.7);
            Ringed(gold, c, 1.7, 1.74);
            for (int i = 0; i < 16; i++)
            {
                bool big = i % 2 == 0;
                double a = Math.PI * i / 8, w = big ? .17 : .12;
                V3 o = new V3(Math.Cos(a), 0, Math.Sin(a)), t = new V3(-Math.Sin(a), 0, Math.Cos(a));
                (big ? black : gold).Quad(c + o * 1.74 - t * w, c + o * 1.74 + t * w, c + o * (big ? 2.1 : 1.94), c + o * 1.74 - t * w, Up);
            }
            return s.Parts;
        }

        // The top of the climb: on the royal dais's bare marble her crown in the middle of a star, a ring of the sixty-four
        // squares of a chessboard round it and the landing's border along the edge.
        public static List<Part> DaisInlay()
        {
            var s = new Set();
            var black = s.New("Dais inlay", Kind.Black);
            var gold = s.New("Dais inlay gilding", Kind.Brass);
            var dark = s.New("Dais inlay crest", Kind.Porphyry);
            var c = new V3(StairHallEasyRules.HubX, DaisTop + .007, StairHallEasyRules.HubZ);
            // the border
            Ringed(gold, c, 6.58, 6.62, 96);
            Ringed(gold, c, 6.86, 6.9, 96);
            Ringed(black, c, 6.9, 7.12, 96);
            Ringed(gold, c, 7.12, 7.16, 96);
            // ... and round the doorstep, from the ring and back to it, inside its marble border (Doorstep), and across its middle: there the last
            // stair's gilt nose comes a centimetre up through the marble
            Around(gold, InlayEdge, .14);
            Around(black, .14, .36);
            Around(gold, .36, StepInside, true);
            foreach (var (p, z0, z1) in new[] { (gold, -StepHalf, -.17), (black, -.17, .17), (gold, .17, StepHalf) })
            {
                V3 lift = Up * StepInlay, sw = OnRing(StepNose + z0), nw = OnRing(StepNose + z1);
                V3 se = new V3(StepEast - StepInside, DaisTop, sw.Z), ne = new V3(se.X, DaisTop, nw.Z);
                p.Quad(sw + lift, se + lift, ne + lift, nw + lift, Up);
                p.Quad(sw, nw, nw + lift, sw + lift, HallMason.X * -1);
                if (z0 == -StepHalf) p.Quad(sw, se, se + lift, sw + lift, HallMason.Z * -1);
                if (z1 == StepHalf) p.Quad(nw, ne, ne + lift, nw + lift, HallMason.Z);
            }
            // the last stair's end comes 9 mm up through the doorstep's marble: more of the same marble over it
            var floor = s.New("Dais doorstep", Kind.Floor);
            {
                const double a = 716.75, b = 718.15, r0 = 8.28, r1 = 10.28, top = DaisTop + .0125, low = DaisTop - .002;
                V3 A = Polar(a, r0, top), B = Polar(a, r1, top), C = Polar(b, r1, top), D = Polar(b, r0, top), u = Out(717.5) * .03, v = On(717.5) * .03, d = Up * (low - top);
                floor.Quad(A, B, C, D, Up);
                floor.Quad(A - v + d, B - v + d, B, A, Up);
                floor.Quad(D, C, C + v + d, D + v + d, Up);
                floor.Quad(A - u + d, A, D, D - u + d, Up);
            }
            // the board bent into a ring: two rows of thirty-two black squares
            Ringed(gold, c, 4.04, 4.1, 64);
            Ringed(gold, c, 5.0, 5.06, 64);
            for (int i = 0; i < 64; i++)
            {
                double r = i % 2 == 0 ? 4.1 : 4.55, a = 2 * Math.PI * i / 64, b = 2 * Math.PI * (i + 1) / 64;
                black.Quad(Round(c, r, a), Round(c, r + .45, a), Round(c, r + .45, b), Round(c, r, b), Up);
            }
            // the star: four long rays, the north one to the crystal bridge, four short, one half of each gold, a gold lozenge between
            const double foot = 1.16;
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * i / 4, w = Math.PI / 8, tip = i % 2 == 0 ? 3.86 : 2.9;
                V3 p0 = Round(c, foot * Math.Cos(w), a), p1 = Round(c, tip, a), l = Round(c, foot, a + w), r = Round(c, foot, a - w);
                gold.Quad(p0, p1, l, p0, Up);
                black.Quad(p0, r, p1, p0, Up);
                V3 o = Round(new V3(), 1, a + w), t = V3.Cross(Up, o), m = Round(c, 3.3, a + w);
                gold.Quad(m - o * .24, m + t * .09, m + o * .24, m - t * .09, Up);
            }
            // her crest
            Ringed(gold, c, 1.0, 1.06, 32);
            for (int i = 0; i < 32; i++) dark.Quad(c, Round(c, 1.0, Math.PI * i / 16), Round(c, 1.0, Math.PI * (i + 1) / 16), c, Up);
            var f = new Frame(c + Up * .006, HallMason.X, HallMason.Z);
            const double k = .62;
            HallMason.Fill(gold, f, new[] { -k * .8, -k * .62, k * .8, -k * .62, k * .86, -k * .36, -k * .86, -k * .36 }, Up);
            HallMason.Fill(gold, f, CrownPoints(k), Up);
            for (int i = 0; i < 9; i += 2) Ringed(gold, f[k * CrownX[i], k * (CrownY[i] + .1)], 0, k * .13, 12);
            return s.Parts;
        }

        static V3 Round(V3 c, double r, double a) => c + new V3(r * Math.Cos(a), 0, r * Math.Sin(a));

        // How far the doorstep's inlay lies over its marble, from where to where in from its open sides, and the middle and the half width of
        // the band across it: over the last stair's nose.
        const double StepInlay = .018, InlayEdge = .1, StepInside = .4, StepNose = 91.48, StepHalf = .21;

        // A flat band `d0` to `d1` in from the doorstep's three open sides, its two ends on the dais's border: they are closed, for that lies a
        // centimetre lower, and so is the inner side of the innermost band.
        static void Around(Part p, double d0, double d1, bool innermost = false)
        {
            Func<double, V3[]> Line = d => new[]
                { OnRing(StepNorth - d), new V3(StepEast - d, DaisTop, StepNorth - d), new V3(StepEast - d, DaisTop, StepSouth + d), OnRing(StepSouth + d) };
            V3 lift = Up * StepInlay;
            V3[] a = Line(d0), b = Line(d1);
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 3; k++)
                {
                    V3 da = (a[i + 1] - a[i]) * (1.0 / 3), db = (b[i + 1] - b[i]) * (1.0 / 3);
                    p.Quad(a[i] + da * k + lift, a[i] + da * (k + 1) + lift, b[i] + db * (k + 1) + lift, b[i] + db * k + lift, Up);
                    if (innermost) p.Quad(b[i] + db * k, b[i] + db * (k + 1), b[i] + db * (k + 1) + lift, b[i] + db * k + lift, b[i] - a[i] + (b[i + 1] - a[i + 1]));
                }
            foreach (int end in new[] { 0, 3 }) p.Quad(a[end], b[end], b[end] + lift, a[end] + lift, HallMason.X * -1);
        }

        // Where a line of the doorstep's at z meets the outer edge of the dais's border, or a circle within it.
        static V3 OnRing(double z, double r = 7.16) => new V3(StairHallEasyRules.HubX + Math.Sqrt(r * r - (z - StairHallEasyRules.HubZ) * (z - StairHallEasyRules.HubZ)), DaisTop, z);

        // A flat strip along a way of points, its middle `off` to the left of the way, `half` either side, mitred.
        static void Strip(Part p, V3[] way, double off, double half)
        {
            int n = way.Length;
            var a = new V3[n];
            var b = new V3[n];
            for (int i = 0; i < n; i++)
            {
                V3 d0 = (way[Math.Max(1, i)] - way[Math.Max(1, i) - 1]).Unit, d1 = (way[Math.Min(n - 1, i + 1)] - way[Math.Min(n - 1, i + 1) - 1]).Unit;
                V3 l0 = V3.Cross(d0, Up), l1 = V3.Cross(d1, Up), mitre = (l0 + l1) * (1 / (1 + V3.Dot(l0, l1)));
                a[i] = way[i] - mitre * (off - half);
                b[i] = way[i] - mitre * (off + half);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                // in pieces: a hand's breadth over eighteen metres is a poor triangle
                int m = Math.Max(1, (int)Math.Ceiling((way[i + 1] - way[i]).Length / 1.5));
                V3 da = (a[i + 1] - a[i]) * (1.0 / m), db = (b[i + 1] - b[i]) * (1.0 / m);
                for (int k = 0; k < m; k++) p.Quad(a[i] + da * k, a[i] + da * (k + 1), b[i] + db * (k + 1), b[i] + db * k, Up);
            }
        }

        static void Ringed(Part p, V3 c, double r0, double r1, int n = 48)
        {
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, b = 2 * Math.PI * (i + 1) / n;
                V3 u = new V3(Math.Cos(a), 0, Math.Sin(a)), w = new V3(Math.Cos(b), 0, Math.Sin(b));
                p.Quad(c + u * r0, c + u * r1, c + w * r1, c + w * r0, Up);
            }
        }
    }
}

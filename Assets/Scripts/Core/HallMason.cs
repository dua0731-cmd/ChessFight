using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;

    // Turned, moulded, swept and carved shapes as plain numbers (R1191), for the grand stair hall's stonework that has to
    // follow its spiral (StairHallRegalia): what a lathe, a moulding plane and a chisel do to a block. No Unity, no UVs
    // (the hall's stone, marble and gold are drawn in world space).
    //
    // An outline is a list of pairs. Going along it the outside is on the right, so an outline from a foot up has its
    // outside at the larger first number. Corners sharper than `crease` degrees keep their edge, the others are smooth.
    public static class HallMason
    {
        // A place on a sweep's way: `U` the outline's first number, `V` its second. At a corner U is the mitre's (longer
        // than 1) and N the way the side before or after it faces.
        public struct Frame
        {
            public V3 At, U, V, N;
            public Frame(V3 at, V3 u, V3 v) { At = at; U = u; V = v; N = u.Unit; }
            public Frame(V3 at, V3 u, V3 v, V3 n) { At = at; U = u; V = v; N = n; }
            public V3 this[double u, double v] => At + U * u + V * v;
        }

        public static readonly V3 X = new V3(1, 0, 0), Y = new V3(0, 1, 0), Z = new V3(0, 0, 1);

        // ------------------------------------------------------------------ outlines

        // Each side of an outline with the normals of its two ends (smooth ones shared with its neighbours).
        struct Side { public double A0, B0, A1, B1; public double N0a, N0b, N1a, N1b; }

        static List<Side> Sides(double[] line, bool closed, double crease)
        {
            int n = line.Length / 2;
            var sides = new List<Side>();
            for (int i = 0; i + 1 < n; i++)
            {
                double a = line[i * 2 + 2] - line[i * 2], b = line[i * 2 + 3] - line[i * 2 + 1], l = Math.Sqrt(a * a + b * b);
                if (l < 1e-9) continue;
                sides.Add(new Side
                {
                    A0 = line[i * 2], B0 = line[i * 2 + 1], A1 = line[i * 2 + 2], B1 = line[i * 2 + 3],
                    N0a = b / l, N0b = -a / l, N1a = b / l, N1b = -a / l,
                });
            }
            double limit = Math.Cos(crease * Math.PI / 180);
            int m = sides.Count;
            var flat = sides.ToArray();
            for (int i = 0; i < m; i++)
            {
                int j = i + 1;
                if (j == m) { if (!closed) break; j = 0; }
                double dot = flat[i].N0a * flat[j].N0a + flat[i].N0b * flat[j].N0b;
                if (dot < limit) continue;
                double x = flat[i].N0a + flat[j].N0a, y = flat[i].N0b + flat[j].N0b, l = Math.Sqrt(x * x + y * y);
                var p = sides[i]; p.N1a = x / l; p.N1b = y / l; sides[i] = p;
                var q = sides[j]; q.N0a = x / l; q.N0b = y / l; sides[j] = q;
            }
            return sides;
        }

        // An outline through a few points with its corners rounded off by quarter bends is easier written as arcs:
        // the points of an arc round (a, b), from angle f to g (degrees), n pieces.
        public static double[] Arc(double a, double b, double ra, double rb, double f, double g, int n)
        {
            var p = new double[n * 2 + 2];
            for (int i = 0; i <= n; i++)
            {
                double t = (f + (g - f) * i / n) * Math.PI / 180;
                p[i * 2] = a + ra * Math.Cos(t);
                p[i * 2 + 1] = b + rb * Math.Sin(t);
            }
            return p;
        }

        public static double[] Join(params double[][] lines)
        {
            var all = new List<double>();
            foreach (var l in lines) all.AddRange(l);
            return all.ToArray();
        }

        // ------------------------------------------------------------------ turned

        // Turned on a lathe: `line` (radius, height) from the foot up, round the axis through `foot` along `up`; x and z
        // stretch it (an oval). `from`..`to` degrees of the turn.
        public static void Lathe(Part p, V3 foot, V3 x, V3 up, V3 z, double[] line, int n, double crease = 38, double from = 0, double to = 360)
        {
            double lx = x.Length, lz = z.Length;
            V3 ux = x.Unit * (1 / lx), uz = z.Unit * (1 / lz);
            bool whole = Math.Abs(to - from - 360) < 1e-6;
            foreach (var s in Sides(line, false, crease))
            {
                int first = -1, second = -1;
                for (int j = 0; j <= n; j++)
                {
                    double a = (from + (to - from) * (whole && j == n ? 0 : j) / n) * Math.PI / 180, c = Math.Cos(a), d = Math.Sin(a);
                    V3 q = x * c + z * d, w = (ux * c + uz * d).Unit;
                    int k = p.Point(foot + q * s.A0 + up * s.B0, (w * s.N0a + up * s.N0b).Unit);
                    int l = p.Point(foot + q * s.A1 + up * s.B1, (w * s.N1a + up * s.N1b).Unit);
                    if (j > 0) { p.Tri(first, second, l); p.Tri(first, l, k); }
                    first = k; second = l;
                }
            }
        }

        public static void Lathe(Part p, V3 foot, double[] line, int n, double crease = 38) => Lathe(p, foot, X, Y, Z, line, n, crease);

        public static void Ball(Part p, V3 c, double r, int n = 12, int m = 6) => Lathe(p, c, Arc(0, 0, r, r, -90, 90, m), n, 80);

        // A ring round the axis `up` through c, its section round.
        public static void Ring(Part p, V3 c, V3 x, V3 up, V3 z, double r, double thick, int n, int m = 6) =>
            Lathe(p, c, x, up, z, Arc(r, 0, thick, thick, -180, 180, m), n, 80);

        // ------------------------------------------------------------------ square

        // A square block with moulded sides: `line` (out, height) from the foot up; its half sides are hx, hz where `out`
        // is 0. Closed on top.
        public static void Pier(Part p, V3 foot, V3 x, V3 up, V3 z, double hx, double hz, double[] line, double crease = 38, bool top = true)
        {
            var sides = Sides(line, false, crease);
            for (int w = 0; w < 4; w++)
            {
                V3 o = w == 0 ? x : w == 1 ? z : w == 2 ? x * -1 : z * -1, t = w == 0 ? z : w == 1 ? x * -1 : w == 2 ? z * -1 : x;
                double ho = w % 2 == 0 ? hx : hz, ht = w % 2 == 0 ? hz : hx;
                foreach (var s in sides)
                {
                    V3 n0 = (o * s.N0a + up * s.N0b).Unit, n1 = (o * s.N1a + up * s.N1b).Unit;
                    V3 a = foot + o * (ho + s.A0) + up * s.B0, b = foot + o * (ho + s.A1) + up * s.B1;
                    int i = p.Point(a - t * (ht + s.A0), n0), j = p.Point(a + t * (ht + s.A0), n0);
                    int k = p.Point(b + t * (ht + s.A1), n1), l = p.Point(b - t * (ht + s.A1), n1);
                    p.Tri(i, j, k); p.Tri(i, k, l);
                }
            }
            if (!top) return;
            double e = line[line.Length - 2], y = line[line.Length - 1];
            Slab4(p, foot + up * y, x * (hx + e), z * (hz + e), up);
        }

        public static void Pier(Part p, V3 foot, double hx, double hz, params double[] line) => Pier(p, foot, X, Y, Z, hx, hz, line);

        // A flat four-cornered face round c.
        public static void Slab4(Part p, V3 c, V3 a, V3 b, V3 n) => p.Quad(c - a - b, c + a - b, c + a + b, c - a + b, n);

        // A box along any three directions (half sides).
        public static void Block(Part p, V3 c, V3 a, V3 b, V3 d)
        {
            Slab4(p, c + a, b, d, a); Slab4(p, c - a, b, d, a * -1);
            Slab4(p, c + b, a, d, b); Slab4(p, c - b, a, d, b * -1);
            Slab4(p, c + d, a, b, d); Slab4(p, c - d, a, b, d * -1);
        }

        // ------------------------------------------------------------------ swept

        // A moulding run along a way. A closed outline (its last pair its first) can have its ends shut.
        public static void Sweep(Part p, IList<Frame> way, double[] line, bool loop = false, double crease = 38, bool ends = false)
        {
            int m = line.Length;
            bool closed = Math.Abs(line[0] - line[m - 2]) < 1e-9 && Math.Abs(line[1] - line[m - 1]) < 1e-9;
            int n = loop ? way.Count + 1 : way.Count;
            foreach (var s in Sides(line, closed, crease))
            {
                int first = -1, second = -1;
                for (int i = 0; i < n; i++)
                {
                    var f = way[i % way.Count];
                    int k = p.Point(f[s.A0, s.B0], (f.N * s.N0a + f.V * s.N0b).Unit), l = p.Point(f[s.A1, s.B1], (f.N * s.N1a + f.V * s.N1b).Unit);
                    if (i > 0) { p.Tri(first, second, l); p.Tri(first, l, k); }
                    first = k; second = l;
                }
            }
            if (!ends || loop) return;
            var flat = new double[closed ? m - 2 : m];
            Array.Copy(line, flat, flat.Length);
            Fill(p, way[0], flat, (way[0].At - way[1].At).Unit);
            Fill(p, way[way.Count - 1], flat, (way[way.Count - 1].At - way[way.Count - 2].At).Unit);
        }

        // A round bar along a way of points.
        public static void Tube(Part p, IList<V3> way, double r, int n, bool loop = false, bool ends = false)
        {
            var frames = Along(way, loop);
            Sweep(p, frames, Arc(0, 0, r, r, -180, 180, n), loop, 91, ends);
        }

        // The two frames of a level corner at `at` between a side facing `before` and one facing `after`; `k0` and `k1` how
        // much of the moulding stands out on each of them (1 all of it).
        public static void Corner(List<Frame> way, V3 at, V3 before, V3 after, double k0 = 1, double k1 = 1)
        {
            double c = V3.Dot(before, after), d = 1 - c * c;
            V3 mitre = before * ((k0 - k1 * c) / d) + after * ((k1 - k0 * c) / d);
            way.Add(new Frame(at, mitre, Y, before * (1 / k0)));
            way.Add(new Frame(at, mitre, Y, after * (1 / k1)));
        }

        // Frames along a way of points that turn no more than the way does.
        public static List<Frame> Along(IList<V3> way, bool loop = false)
        {
            int n = way.Count;
            var frames = new List<Frame>(n);
            V3 u = new V3();
            for (int i = 0; i < n; i++)
            {
                V3 a = way[loop ? (i + n - 1) % n : Math.Max(0, i - 1)], b = way[loop ? (i + 1) % n : Math.Min(n - 1, i + 1)], t = (b - a).Unit;
                if (i == 0) u = V3.Cross(Math.Abs(t.Y) < .9 ? Y : X, t);
                u = (u - t * V3.Dot(u, t)).Unit;
                frames.Add(new Frame(way[i], u, V3.Cross(t, u) * -1));
            }
            return frames;
        }

        // A hanging rope or chain from a to b, `sag` low in its middle.
        public static List<V3> Hanging(V3 a, V3 b, double sag, int n)
        {
            var way = new List<V3>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                double t = i / (double)n;
                way.Add(a + (b - a) * t + new V3(0, -4 * sag * t * (1 - t), 0));
            }
            return way;
        }

        // ------------------------------------------------------------------ carved

        // A flat plate cut to an outline (pairs along f.U and f.V round it, either way), `deep` metres out along `n`, its
        // front edge cut off by `bevel`.
        public static void Plate(Part p, Frame f, V3 n, double[] outline, double deep, double bevel = 0)
        {
            var line = Area(outline) < 0 ? Reversed(outline) : outline;
            int m = line.Length / 2;
            var inner = bevel > 0 ? Inset(line, bevel) : line;
            Fill(p, new Frame(f.At + n * deep, f.U, f.V), inner, n);
            for (int i = 0; i < m; i++)
            {
                int j = (i + 1) % m;
                double a = line[j * 2] - line[i * 2], b = line[j * 2 + 1] - line[i * 2 + 1];
                V3 o = (f.U * b - f.V * a).Unit;
                V3 p0 = f[line[i * 2], line[i * 2 + 1]], p1 = f[line[j * 2], line[j * 2 + 1]];
                p.Quad(p0, p1, p1 + n * (deep - bevel), p0 + n * (deep - bevel), o);
                if (bevel <= 0) continue;
                V3 q0 = f[inner[i * 2], inner[i * 2 + 1]] + n * deep, q1 = f[inner[j * 2], inner[j * 2 + 1]] + n * deep;
                p.Quad(p0 + n * (deep - bevel), p1 + n * (deep - bevel), q1, q0, (o + n).Unit);
            }
        }

        static double Area(double[] line)
        {
            double a = 0;
            for (int i = 0, n = line.Length / 2; i < n; i++)
            {
                int j = (i + 1) % n;
                a += line[i * 2] * line[j * 2 + 1] - line[j * 2] * line[i * 2 + 1];
            }
            return a * .5;
        }

        static double[] Reversed(double[] line)
        {
            int n = line.Length / 2;
            var r = new double[line.Length];
            for (int i = 0; i < n; i++) { r[i * 2] = line[(n - 1 - i) * 2]; r[i * 2 + 1] = line[(n - 1 - i) * 2 + 1]; }
            return r;
        }

        // Every side moved inwards by d (counterclockwise outline).
        static double[] Inset(double[] line, double d)
        {
            int n = line.Length / 2;
            var r = new double[line.Length];
            for (int i = 0; i < n; i++)
            {
                int h = (i + n - 1) % n, j = (i + 1) % n;
                double ax = line[i * 2] - line[h * 2], ay = line[i * 2 + 1] - line[h * 2 + 1], al = Math.Max(1e-9, Math.Sqrt(ax * ax + ay * ay));
                double bx = line[j * 2] - line[i * 2], by = line[j * 2 + 1] - line[i * 2 + 1], bl = Math.Max(1e-9, Math.Sqrt(bx * bx + by * by));
                double nx = -ay / al - by / bl, ny = ax / al + bx / bl;
                double k = d / Math.Max(.35, (nx * nx + ny * ny) * .5);
                r[i * 2] = line[i * 2] + nx * k;
                r[i * 2 + 1] = line[i * 2 + 1] + ny * k;
            }
            return r;
        }

        // The face inside an outline (ear by ear; its corners in any order round it, no corner twice).
        public static void Fill(Part p, Frame f, double[] line, V3 n)
        {
            if (Area(line) < 0) line = Reversed(line);
            int m = line.Length / 2;
            var at = new int[m];
            var left = new List<int>(m);
            for (int i = 0; i < m; i++) { at[i] = p.Point(f[line[i * 2], line[i * 2 + 1]], n); left.Add(i); }
            for (int guard = m * m; left.Count > 3 && guard > 0; guard--)
            {
                bool cut = false;
                for (int i = 0; i < left.Count; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Turn(line, a, b, c) <= 1e-12) continue;
                    bool ear = true;
                    foreach (int k in left)
                        if (k != a && k != b && k != c && Turn(line, a, b, k) >= 0 && Turn(line, b, c, k) >= 0 && Turn(line, c, a, k) >= 0) { ear = false; break; }
                    if (!ear) continue;
                    p.Tri(at[a], at[b], at[c]);
                    left.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            for (int i = 1; i + 1 < left.Count; i++) p.Tri(at[left[0]], at[left[i]], at[left[i + 1]]);
        }

        static double Turn(double[] l, int a, int b, int c) =>
            (l[b * 2] - l[a * 2]) * (l[c * 2 + 1] - l[a * 2 + 1]) - (l[b * 2 + 1] - l[a * 2 + 1]) * (l[c * 2] - l[a * 2]);

        // A cut stone: a point above, a point below, `n` flat facets round its girdle.
        public static void Gem(Part p, V3 c, V3 up, double r, double above, double below, int n)
        {
            V3 x = V3.Cross(up, Math.Abs(up.Y) < .9 ? Y : X).Unit, z = V3.Cross(x, up);
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, b = 2 * Math.PI * (i + 1) / n;
                V3 q = c + x * (r * Math.Cos(a)) + z * (r * Math.Sin(a)), w = c + x * (r * Math.Cos(b)) + z * (r * Math.Sin(b)), o = (q + w) * .5 - c;
                p.Quad(q, w, c + up * above, q, o + up * (r * r / above));
                p.Quad(q, w, c - up * below, q, o - up * (r * r / below));
            }
        }
    }
}

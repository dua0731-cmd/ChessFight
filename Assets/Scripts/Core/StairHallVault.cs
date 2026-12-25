using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // The grand stair hall's ceiling and its landing's parapet as plain numbers (R1177: "대계단은 실내 공간인데 하늘이 뻥 뚫려있어
    // ... 천장도 지어줘", and the landing's left side made part of the way). Section frame: x east, y up, z north, metres.
    // No Unity: Course01v4Builder.GrandStairHallCeiling turns each Part into a mesh, the tests measure them, and
    // Tests/Network's dump writes them out for the Blender pictures.
    //
    //   Nave     over the stair and the landing, z 12 .. 92: a barrel from wall top to wall top, as high as the dome, with
    //            stone ribs, gold panel frames and a milky skylight down its crown
    //   Dome     a stone skin behind the lattice's north half; the south half stays an open lattice under the nave
    //   Foyer, Porch, Balcony, Runout: lower barrels over the rest of the way, and the walls that close their ends
    //
    // Every face looks into the hall; the faces of `Solid` parts are the colliders too, so what flies up from inside meets
    // the ceiling and what comes from outside passes it.
    public static class StairHallVault
    {
        public enum Kind { Stone, Web, Gold, Silver, Glass, Crystal }

        public struct V3
        {
            public double X, Y, Z;
            public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
            public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
            public double Length => Math.Sqrt(Dot(this, this));
            public V3 Unit { get { double l = Length; return l < 1e-9 ? new V3(0, 1, 0) : this * (1 / l); } }
        }

        // One mesh: triangles wound as Unity draws them (the cross product of its edges is its face's way).
        public sealed class Part
        {
            public string Name;
            public Kind Kind;
            public bool Solid;
            public readonly List<V3> Points = new List<V3>();
            public readonly List<V3> Normals = new List<V3>();
            public readonly List<int> Triangles = new List<int>();

            int Add(V3 p, V3 n) { Points.Add(p); Normals.Add(n); return Points.Count - 1; }

            // A flat four-sided face a b c d (in order round it) that looks the way `toward` points.
            public void Quad(V3 a, V3 b, V3 c, V3 d, V3 toward)
            {
                var n = V3.Cross(c - a, d - b);
                if (n.Length < 1e-9) return;
                n = n.Unit;
                bool flip = V3.Dot(n, toward) < 0;
                if (flip) n = n * -1;
                int i = Add(a, n), j = Add(b, n), k = Add(c, n), l = Add(d, n);
                if (flip) { int t = j; j = l; l = t; }
                Half(i, j, k);
                Half(i, k, l);
            }

            // One triangle, unless the face is pinched to a line there.
            void Half(int a, int b, int c)
            {
                if (V3.Cross(Points[b] - Points[a], Points[c] - Points[a]).Length > 1e-7) Triangles.AddRange(new[] { a, b, c });
            }

            // A smooth sheet through p[i, j]; its faces look the way `toward` says at each point.
            public void Sheet(V3[,] p, Func<V3, V3> toward)
            {
                int n = p.GetLength(0), m = p.GetLength(1);
                var sum = new V3[n, m];
                for (int i = 0; i + 1 < n; i++)
                    for (int j = 0; j + 1 < m; j++)
                    {
                        var c = V3.Cross(p[i + 1, j + 1] - p[i, j], p[i + 1, j] - p[i, j + 1]);
                        if (V3.Dot(c, toward(p[i, j])) < 0) c = c * -1;
                        sum[i, j] += c; sum[i + 1, j] += c; sum[i, j + 1] += c; sum[i + 1, j + 1] += c;
                    }
                var at = new int[n, m];
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < m; j++) at[i, j] = Add(p[i, j], sum[i, j].Unit);
                for (int i = 0; i + 1 < n; i++)
                    for (int j = 0; j + 1 < m; j++)
                    {
                        Face(at[i, j], at[i + 1, j], at[i + 1, j + 1], toward);
                        Face(at[i, j], at[i + 1, j + 1], at[i, j + 1], toward);
                    }
            }

            void Face(int a, int b, int c, Func<V3, V3> toward)
            {
                var n = V3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
                if (n.Length < 1e-7) return;   // a sheet pinched to a point
                if (V3.Dot(n, toward(Points[a])) < 0) Triangles.AddRange(new[] { a, c, b });
                else Triangles.AddRange(new[] { a, b, c });
            }

            public void Box(double x0, double x1, double y0, double y1, double z0, double z1)
            {
                Func<int, int, int, V3> P = (i, j, k) => new V3(i == 0 ? x0 : x1, j == 0 ? y0 : y1, k == 0 ? z0 : z1);
                Quad(P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), new V3(-1, 0, 0));
                Quad(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), new V3(1, 0, 0));
                Quad(P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), P(0, 0, 1), new V3(0, -1, 0));
                Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), new V3(0, 1, 0));
                Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), new V3(0, 0, -1));
                Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), new V3(0, 0, 1));
            }
        }

        // ------------------------------------------------------------------ the hall's numbers (the models')

        public const double WallTop = 26, HubZ = 92, DomeFoot = 25.4, DomeRise = 20, DomeFlat = 6.2, DomeReach = 25.2;
        public const double NaveSouth = 12.6, NaveReach = 29.35, NaveRise = 20.35, Bay = 7.94;
        public const double FoyerHalf = 20.95, FoyerSpring = 13.1, FoyerRise = 8, FoyerSouth = -.35, FoyerWall = 10.6;
        public const double PorchHalf = 8.55, PorchSpring = 10.3, PorchRise = 4, PorchSouth = -13.1, PorchWall = 8.2;
        public const double GateHalf = 9.7, GateSpring = 25.4, GateRise = 10, GateNorth = 129.4;
        public const double RunHalf = 6.62, RunSpring = 22.2, RunRise = 3.5, RunNorth = 158.3, RunFloor = 16;
        // The balcony's high barrel runs on over the gallery's first three bays: over the clock gate (its pediment 28.3 m
        // high) stays the room an eagle with a pawn under it needs. With a wall there, and the gate's own arch too low for
        // it, the eagles' way left the hall by the side and ran under the gallery's floor (the PC's check of R1177).
        public const double RunBay = (RunNorth - GateNorth) / 7, HighNorth = GateNorth + 3 * RunBay;
        public const string GalleryEnd = "Hall gallery end wall";

        // A barrel's cross-section: flat over |x| < Flat, quarter ellipses (Reach x Rise) down to Foot either side.
        // t runs 0 (west foot) .. 90 (west edge of the flat) and 90 .. 180 (east), the flat between.
        public sealed class Barrel
        {
            public double Flat, Reach, Foot, Rise;
            public double Half => Flat + Reach;

            public V3 At(int side, double t, double z, double lift = 0)
            {
                double a = t * Math.PI / 180;
                var p = new V3(side * (Flat + Reach * Math.Cos(a)), Foot + Rise * Math.Sin(a), z);
                return lift == 0 ? p : p + In(side, t) * lift;
            }

            // Into the hall, square to the surface.
            public V3 In(int side, double t)
            {
                double a = t * Math.PI / 180;
                return new V3(-side * Rise * Math.Cos(a), -Reach * Math.Sin(a), 0).Unit;
            }

            public double Height(double x)
            {
                double u = (Math.Abs(x) - Flat) / Reach;
                return u <= 0 ? Foot + Rise : u >= 1 ? Foot : Foot + Rise * Math.Sqrt(1 - u * u);
            }
        }

        public static readonly Barrel Nave = new Barrel { Flat = DomeFlat, Reach = NaveReach, Foot = DomeFoot, Rise = NaveRise };
        public static readonly Barrel Foyer = new Barrel { Flat = 0, Reach = FoyerHalf, Foot = FoyerSpring, Rise = FoyerRise };
        public static readonly Barrel Porch = new Barrel { Flat = 0, Reach = PorchHalf, Foot = PorchSpring, Rise = PorchRise };
        public static readonly Barrel Gate = new Barrel { Flat = 0, Reach = GateHalf, Foot = GateSpring, Rise = GateRise };
        public static readonly Barrel Run = new Barrel { Flat = 0, Reach = RunHalf, Foot = RunSpring, Rise = RunRise };

        // The dome's skin, .35 m behind its lattice.
        static V3 DomeAt(double phi, double t)
        {
            double a = t * Math.PI / 180, f = phi * Math.PI / 180, r = DomeFlat + (DomeReach + .35) * Math.Cos(a);
            return new V3(r * Math.Cos(f), DomeFoot + NaveRise * Math.Sin(a), HubZ + r * Math.Sin(f));
        }

        // How high the ceiling is over (x, z), NaN where the hall has none (outside its walls).
        public static double CeilingOver(double x, double z)
        {
            double ax = Math.Abs(x);
            if (z >= PorchSouth && z < FoyerSouth) return ax <= PorchHalf ? Porch.Height(x) : double.NaN;
            if (z >= FoyerSouth && z < NaveSouth) return ax <= FoyerHalf ? Foyer.Height(x) : double.NaN;
            if (z >= NaveSouth && z <= HubZ) return ax <= Nave.Half ? Nave.Height(x) : double.NaN;
            double r = Math.Sqrt(x * x + (z - HubZ) * (z - HubZ));
            if (z > HubZ && r <= DomeFlat + DomeReach + .35)
            {
                double u = (r - DomeFlat) / (DomeReach + .35);
                double y = u <= 0 ? DomeFoot + NaveRise : DomeFoot + NaveRise * Math.Sqrt(Math.Max(0, 1 - u * u));
                return ax < GateHalf ? Math.Max(y, Gate.Height(x)) : y;
            }
            if (z > HubZ && z <= HighNorth) return ax <= GateHalf ? Gate.Height(x) : double.NaN;
            if (z > HighNorth && z <= RunNorth) return ax <= RunHalf ? Run.Height(x) : double.NaN;
            return double.NaN;
        }

        // ------------------------------------------------------------------ building

        sealed class Set
        {
            public readonly List<Part> Parts = new List<Part>();
            public Part New(string name, Kind kind, bool solid = false)
            {
                var p = new Part { Name = name, Kind = kind, Solid = solid };
                Parts.Add(p);
                return p;
            }
        }

        static readonly V3 Down = new V3(0, -1, 0);

        public static List<Part> Ceiling()
        {
            var s = new Set();
            BuildNave(s);
            BuildDome(s);
            BuildLow(s, "foyer", Foyer, FoyerSouth, NaveSouth, 4, new[] { 0.0, 30, 60, 90 }, .8, .55);
            BuildLow(s, "porch", Porch, PorchSouth, FoyerSouth, 4, new[] { 0.0, 45, 90 }, .5, .3);
            BuildGate(s);
            BuildRun(s);
            BuildEnds(s);
            BuildSides(s);
            return s.Parts;
        }

        static void BuildNave(Set s)
        {
            const int bays = 10, arc = 5;
            var t = new[] { 0.0, 22.5, 45, 67.5, 90 };
            for (int half = 0; half < 2; half++)
            {
                string tag = half == 0 ? " south" : " north";
                var skin = s.New("Hall ceiling nave" + tag, Kind.Web, true);
                var ribs = s.New("Hall ceiling nave ribs" + tag, Kind.Stone);
                var gold = s.New("Hall ceiling nave gilding" + tag, Kind.Gold);
                var glass = s.New("Hall ceiling skylight" + tag, Kind.Glass, true);
                var bars = s.New("Hall ceiling skylight bars" + tag, Kind.Silver);
                int b0 = half * bays / 2, b1 = b0 + bays / 2;
                double z0 = NaveSouth + b0 * Bay, z1 = NaveSouth + b1 * Bay;
                for (int side = -1; side <= 1; side += 2)
                {
                    Curve(skin, Nave, side, 0, 90, z0, z1, 24, 5);
                    foreach (double at in new[] { 22.5, 45, 67.5 }) Purlin(ribs, gold, Nave, side, at, z0, z1, .55, .5);
                    for (int b = b0; b < b1; b++)
                        for (int c = 0; c + 1 < t.Length; c++)
                        {
                            Frame(gold, Nave, side, t[c] + (c == 0 ? 4 : 2.6), t[c + 1] - 2.6, NaveSouth + b * Bay + 1.15, NaveSouth + (b + 1) * Bay - 1.15, arc, .16);
                            if (c > 0) Rosette(gold, Nave, side, (t[c] + t[c + 1]) * .5, NaveSouth + (b + .5) * Bay, .62);
                        }
                }
                for (int b = b0; b <= b1; b++)
                    if (b < b1 || half == 1) Rib(ribs, gold, Nave, Math.Min(NaveSouth + b * Bay + (b == 0 ? .5 : 0), HubZ - .9), 1.05, 1.0, 28, b == bays ? 89.9 : 90);   // the last one not across the dome's round window
                // The crown between the two curves: a stone border round one pane a bay; the last bay runs into the
                // dome's crown ring and is stone, cut round the ring.
                double y = DomeFoot + NaveRise;
                for (int b = b0; b < b1; b++)
                {
                    double a = NaveSouth + b * Bay, e = a + Bay;
                    if (b == bays - 1) { CrownEnd(skin, y, a); continue; }
                    double px = 4.7, pa = a + 1.1, pe = e - 1.1;
                    Level(skin, -DomeFlat, DomeFlat, a, pa, y);
                    Level(skin, -DomeFlat, DomeFlat, pe, e, y);
                    Level(skin, -DomeFlat, -px, pa, pe, y);
                    Level(skin, px, DomeFlat, pa, pe, y);
                    Level(glass, -px, px, pa, pe, y + .3);
                    Rim(gold, -px, px, pa, pe, y, .3);
                    for (int k = -1; k <= 1; k++) bars.Box(k * px * .5 - .07, k * px * .5 + .07, y + .1, y + .28, pa, pe);
                    for (int k = 1; k <= 2; k++) { double at = pa + (pe - pa) * k / 3; bars.Box(-px, px, y + .12, y + .26, at - .07, at + .07); }
                }
                // Where the curves meet the crown, and along the walls' tops.
                for (int side = -1; side <= 1; side += 2)
                {
                    double x = side * DomeFlat;
                    double ze = half == 1 ? HubZ - 7 : z1;
                    ribs.Box(x - .4, x + .4, y - .6, y, z0, ze);
                    gold.Box(x - .22, x + .22, y - .68, y - .6, z0, ze);
                    double w0 = side < 0 ? -35.3 : 33.7, w1 = side < 0 ? -33.7 : 35.3;
                    ribs.Box(w0, w1, WallTop - .1, WallTop + .75, z0 - (half == 0 ? .6 : 0), half == 1 ? HubZ - 1.4 : z1);
                    double g0 = side < 0 ? -33.7 : 33.62, g1 = side < 0 ? -33.62 : 33.7;
                    gold.Box(g0, g1, WallTop + .3, WallTop + .55, z0 - (half == 0 ? .6 : 0), half == 1 ? HubZ - 1.4 : z1);
                }
            }
        }

        // The last bay's flat crown, round the dome's crown ring (its rim is 5 .. 8.4 m out, so a hole of 7 hides under it).
        static void CrownEnd(Part skin, double y, double z0)
        {
            const int n = 16;
            var p = new V3[n + 1, 2];
            for (int i = 0; i <= n; i++)
            {
                double x = -DomeFlat + 2 * DomeFlat * i / n;
                p[i, 0] = new V3(x, y, z0);
                p[i, 1] = new V3(x, y, HubZ - Math.Sqrt(49 - x * x));
            }
            skin.Sheet(p, _ => Down);
        }

        static void BuildDome(Set s)
        {
            var skin = s.New("Hall ceiling dome", Kind.Web, true);
            const int n = 72, m = 16;
            var p = new V3[n + 1, m + 1];
            for (int i = 0; i <= n; i++)
            {
                double phi = 180.0 * i / n, from = 0;
                // Over the balcony the skin starts where the gate's barrel runs into it.
                if (Math.Abs(DomeAt(phi, 0).X) < GateHalf)
                {
                    double lo = 0, hi = 60;
                    for (int k = 0; k < 40; k++)
                    {
                        double mid = (lo + hi) * .5;
                        var q = DomeAt(phi, mid);
                        if (q.Y < Gate.Height(q.X)) lo = mid; else hi = mid;
                    }
                    from = lo;
                }
                for (int j = 0; j <= m; j++) p[i, j] = DomeAt(phi, from + (90 - from) * j / m);
            }
            var middle = new V3(0, DomeFoot - 4, HubZ);
            skin.Sheet(p, q => middle - q);

            // The great arch between the nave's barrel and the narrower dome, over the two corner columns.
            var arch = s.New("Hall ceiling great arch", Kind.Stone, true);
            var gold = s.New("Hall ceiling great arch gilding", Kind.Gold);
            var dome = new Barrel { Flat = DomeFlat, Reach = DomeReach + .35, Foot = DomeFoot, Rise = NaveRise };
            for (int side = -1; side <= 1; side += 2)
            {
                var c = new V3[25, 2];
                for (int i = 0; i <= 24; i++) { c[i, 0] = dome.At(side, 90.0 * i / 24, HubZ); c[i, 1] = Nave.At(side, 90.0 * i / 24, HubZ); }
                arch.Sheet(c, _ => new V3(0, 0, -1));
            }
            Rib(arch, gold, dome, HubZ - .55, 1.3, .55, 28, 87);
        }

        // The lower rooms' barrels: the skin, ribs at the bays' ends, one gold-framed panel a cell.
        static void BuildLow(Set s, string name, Barrel b, double z0, double z1, int bays, double[] t, double width, double depth, bool first = true)
        {
            var skin = s.New("Hall ceiling " + name, Kind.Web, true);
            var ribs = s.New("Hall ceiling " + name + " ribs", Kind.Stone);
            var gold = s.New("Hall ceiling " + name + " gilding", Kind.Gold);
            double bay = (z1 - z0) / bays, gap = width * .5 + .3;
            for (int side = -1; side <= 1; side += 2)
            {
                Curve(skin, b, side, 0, 90, z0, z1, 16, 2);
                for (int k = 0; k < bays; k++)
                    for (int c = 0; c + 1 < t.Length; c++)
                    {
                        double pad = gap / b.Reach * 57.3 * .8;
                        Frame(gold, b, side, t[c] + pad, t[c + 1] - pad, z0 + k * bay + gap, z0 + (k + 1) * bay - gap, 6, .1);
                    }
                for (int c = 1; c + 1 < t.Length; c++) Purlin(ribs, gold, b, side, t[c], z0, z1, width * .5, depth * .5);
            }
            Purlin(ribs, gold, b, 1, 90, z0, z1, width * .7, depth * .8);
            for (int k = first ? 0 : 1; k <= bays; k++)
                Rib(ribs, gold, b, z0 + k * bay + (k == 0 ? width * .5 : k == bays ? -width * .5 : 0), width, depth, 20);
        }

        static void BuildGate(Set s)
        {
            // Over the balcony: from the dome's skin back to the wall over the clock gate.
            var skin = s.New("Hall ceiling balcony", Kind.Web, true);
            var ribs = s.New("Hall ceiling balcony ribs", Kind.Stone);
            var gold = s.New("Hall ceiling balcony gilding", Kind.Gold);
            for (int side = -1; side <= 1; side += 2)
            {
                var p = new V3[21, 3];
                var edge = new V3[21];
                for (int i = 0; i <= 20; i++)
                {
                    var q = Gate.At(side, 90.0 * i / 20, 0);
                    double k = Math.Min(1, (q.Y - DomeFoot) / NaveRise), r = DomeFlat + (DomeReach + .35) * Math.Sqrt(1 - k * k);
                    double z = HubZ + Math.Sqrt(r * r - q.X * q.X);
                    edge[i] = new V3(q.X, q.Y, z);
                    for (int j = 0; j < 3; j++) p[i, j] = new V3(q.X, q.Y, z + (HighNorth - z) * j / 2.0);
                }
                skin.Sheet(p, q => new V3(0, GateSpring - 2, q.Z) - q);
                // The groin where the two run together, a stone roll with a gold edge.
                for (int i = 0; i < 20; i++)
                {
                    int e = i;
                    var n0 = Gate.In(side, 90.0 * e / 20); var n1 = Gate.In(side, 90.0 * (e + 1) / 20);
                    var south = new V3(0, 0, -1);
                    V3 a0 = edge[e] + south * .35, a1 = edge[e + 1] + south * .35;
                    ribs.Quad(a0 - n0 * .35, a1 - n1 * .35, a1 + n1 * .3, a0 + n0 * .3, south);
                    ribs.Quad(a0 + n0 * .3, a1 + n1 * .3, edge[e + 1] - south * .6 + n1 * .3, edge[e] - south * .6 + n0 * .3, n0);
                    ribs.Quad(edge[e] - south * .6 + n0 * .3, edge[e + 1] - south * .6 + n1 * .3, edge[e + 1] - south * .6 - n1 * .05, edge[e] - south * .6 - n0 * .05, south * -1);   // seen from the gallery, looking back
                    gold.Quad(a0 + n0 * .3 + south * .04, a1 + n1 * .3 + south * .04, a1 + n1 * .16 + south * .04, a0 + n0 * .16 + south * .04, south);
                }
            }
            Rib(ribs, gold, Gate, GateNorth - 3.2, .6, .35, 20);
            for (int b = 0; b <= 3; b++) Rib(ribs, gold, Gate, GateNorth + b * RunBay - (b == 3 ? .3 : 0), .6, .4, 20);
            // a corbel under each rib's foot
            for (int side = -1; side <= 1; side += 2)
                for (int b = 0; b <= 3; b++)
                {
                    double x = side * GateHalf, z = GateNorth + b * RunBay - (b == 3 ? .3 : 0);
                    ribs.Box(Math.Min(x, x - side * .5), Math.Max(x, x - side * .5), GateSpring - .5, GateSpring + .1, z - .36, z + .36);
                }
            var wall = s.New("Hall clerestory walls", Kind.Stone, true);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int b = 0; b < 3; b++)
                    for (int c = 0; c < 2; c++)
                        Frame(gold, Gate, side, 45 * c + 5, 45 * c + 41, GateNorth + b * RunBay + .75, GateNorth + (b + 1) * RunBay - .75, 8, .1);
                Purlin(ribs, gold, Gate, side, 45, GateNorth, HighNorth, .35, .25);
                // Over the gallery's walls: a ledge out to the barrel's foot and a low wall up to it.
                double x0 = side * RunHalf, x1 = side * GateHalf;
                wall.Quad(new V3(x0, RunSpring + .05, GateNorth), new V3(x1, RunSpring + .05, GateNorth), new V3(x1, RunSpring + .05, HighNorth), new V3(x0, RunSpring + .05, HighNorth), new V3(0, 1, 0));
                wall.Quad(new V3(x1, RunSpring, GateNorth), new V3(x1, RunSpring, HighNorth), new V3(x1, GateSpring, HighNorth), new V3(x1, GateSpring, GateNorth), new V3(-side, 0, 0));
                gold.Box(Math.Min(x1, x1 - side * .1), Math.Max(x1, x1 - side * .1), GateSpring - .12, GateSpring, GateNorth, HighNorth);
            }
            Purlin(ribs, gold, Gate, 1, 90, GateNorth, HighNorth, .42, .32);
        }

        // The runout to the exit arch: walls with a glazed arch a bay behind the rails, under a low barrel.
        static void BuildRun(Set s)
        {
            // No rib at its mouth: the moulding round the arch frames it, and an eagle's wing tip brushed the rib.
            BuildLow(s, "gallery", Run, HighNorth, RunNorth, 4, new[] { 0.0, 45, 90 }, .5, .28, false);
            var wall = s.New("Hall gallery walls", Kind.Stone);
            var gold = s.New("Hall gallery walls gilding", Kind.Gold);
            var glass = s.New("Hall gallery windows", Kind.Glass);
            var bars = s.New("Hall gallery window bars", Kind.Silver);
            const int bays = 7;
            const double half = 1.15, sill = 17.9, spring = 19.9, deep = .3, bottom = 8;
            double bay = RunBay;
            Func<double, double> Arch = u => Math.Abs(u) >= half ? sill : spring + Math.Sqrt(half * half - u * u);
            for (int side = -1; side <= 1; side += 2)
            {
                var into = new V3(-side, 0, 0);
                for (int b = 0; b < bays; b++)
                {
                    double a = GateNorth + b * bay, e = a + bay, m = (a + e) * .5;
                    wall.Quad(OnWall(side, a, bottom), OnWall(side, e, bottom), OnWall(side, e, sill), OnWall(side, a, sill), into);
                    wall.Quad(OnWall(side, a, sill), OnWall(side, m - half, sill), OnWall(side, m - half, RunSpring + .05), OnWall(side, a, RunSpring + .05), into);
                    wall.Quad(OnWall(side, m + half, sill), OnWall(side, e, sill), OnWall(side, e, RunSpring + .05), OnWall(side, m + half, RunSpring + .05), into);
                    const int n = 14;
                    for (int i = 0; i < n; i++)
                    {
                        double u0 = -half * Math.Cos(Math.PI * i / n), u1 = -half * Math.Cos(Math.PI * (i + 1) / n);
                        double y0 = i == 0 ? spring : Arch(u0), y1 = i == n - 1 ? spring : Arch(u1);
                        wall.Quad(OnWall(side, m + u0, y0), OnWall(side, m + u1, y1), OnWall(side, m + u1, RunSpring + .05), OnWall(side, m + u0, RunSpring + .05), into);
                        var toward = OnWall(side, m, spring) - OnWall(side, m + (u0 + u1) * .5, (y0 + y1) * .5);
                        wall.Quad(OnWall(side, m + u0, y0), OnWall(side, m + u1, y1), OnWall(side, m + u1, y1, deep), OnWall(side, m + u0, y0, deep), toward);
                        glass.Quad(OnWall(side, m + u0, sill, deep), OnWall(side, m + u1, sill, deep), OnWall(side, m + u1, y1, deep), OnWall(side, m + u0, y0, deep), into);
                        // a gold moulding round the arch
                        double k = 1.13;
                        gold.Quad(OnWall(side, m + u0, y0, -.03), OnWall(side, m + u1, y1, -.03), OnWall(side, m + u1 * k, spring + (y1 - spring) * k, -.03), OnWall(side, m + u0 * k, spring + (y0 - spring) * k, -.03), into);
                    }
                    wall.Quad(OnWall(side, m - half, sill), OnWall(side, m - half, spring), OnWall(side, m - half, spring, deep), OnWall(side, m - half, sill, deep), new V3(0, 0, 1));
                    wall.Quad(OnWall(side, m + half, sill), OnWall(side, m + half, spring), OnWall(side, m + half, spring, deep), OnWall(side, m + half, sill, deep), new V3(0, 0, -1));
                    wall.Quad(OnWall(side, m - half, sill), OnWall(side, m + half, sill), OnWall(side, m + half, sill, deep), OnWall(side, m - half, sill, deep), new V3(0, 1, 0));
                    for (int j = -1; j <= 1; j += 2)
                        gold.Quad(OnWall(side, m + j * half, sill, -.03), OnWall(side, m + j * half, spring, -.03), OnWall(side, m + j * half * 1.13, spring, -.03), OnWall(side, m + j * half * 1.13, sill, -.03), into);
                    double x0 = Math.Min(side * (RunHalf + .18), side * (RunHalf + .26)), x1 = Math.Max(side * (RunHalf + .18), side * (RunHalf + .26));
                    for (int j = -1; j <= 1; j++) bars.Box(x0, x1, sill, Arch(j * .57), m + j * .57 - .035, m + j * .57 + .035);
                    for (double h = sill + .65; h < spring + .5; h += .65) bars.Box(x0, x1, h - .035, h + .035, m - half, m + half);
                    // the sill's course
                    double g0 = Math.Min(side * (RunHalf - .07), side * RunHalf), g1 = Math.Max(side * (RunHalf - .07), side * RunHalf);
                    gold.Box(g0, g1, sill - .3, sill - .18, a, e);
                }
                for (int b = 0; b <= bays; b++)
                {
                    double z = GateNorth + b * bay + (b == 0 ? .28 : b == bays ? -.28 : 0);
                    double p0 = Math.Min(side * (RunHalf - .2), side * RunHalf), p1 = Math.Max(side * (RunHalf - .2), side * RunHalf);
                    double q0 = Math.Min(side * (RunHalf - .26), side * RunHalf), q1 = Math.Max(side * (RunHalf - .26), side * RunHalf);
                    wall.Box(p0, p1, bottom, RunSpring - .3, z - .25, z + .25);
                    gold.Box(q0, q1, RunSpring - .3, RunSpring + .02, z - .31, z + .31);
                }
                double c0 = Math.Min(side * (RunHalf - .14), side * RunHalf), c1 = Math.Max(side * (RunHalf - .14), side * RunHalf);
                wall.Box(c0, c1, RunSpring - .22, RunSpring + .1, GateNorth, RunNorth);
            }
        }

        // A point on the gallery's wall, `back` metres into it.
        static V3 OnWall(int side, double z, double y, double back = 0) => new V3(side * (RunHalf + back), y, z);

        // The walls between a low room's barrel and a higher one, and at the way's two ends.
        static void BuildEnds(Set s)
        {
            var wall = s.New("Hall end walls", Kind.Stone, true);
            var gold = s.New("Hall end walls gilding", Kind.Gold);
            var glass = s.New("Hall rose window", Kind.Glass);
            var bars = s.New("Hall rose window bars", Kind.Silver);
            // South end of the nave, over the foyer's barrel, with a rose window.
            const double rose = 5.2, roseY = 32.6;
            var xs = Steps(-Nave.Half, Nave.Half, 48, -FoyerHalf, FoyerHalf, -rose, rose, -23, 23);
            var north = new V3(0, 0, 1);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double a = xs[i], b = xs[i + 1], m = (a + b) * .5, q = NaveSouth;
                double side = Math.Abs(m) < 23 ? FoyerWall : WallTop - .8;   // the outer wall begins about x 21
                double la = Math.Abs(m) < FoyerHalf ? Foyer.Height(a) - .1 : side, lb = Math.Abs(m) < FoyerHalf ? Foyer.Height(b) - .1 : side;
                double ha = Nave.Height(a), hb = Nave.Height(b);
                if (Math.Abs(m) < rose)
                {
                    double ra = Math.Sqrt(Math.Max(0, rose * rose - a * a)), rb = Math.Sqrt(Math.Max(0, rose * rose - b * b));
                    wall.Quad(new V3(a, la, q), new V3(b, lb, q), new V3(b, roseY - rb, q), new V3(a, roseY - ra, q), north);
                    wall.Quad(new V3(a, roseY + ra, q), new V3(b, roseY + rb, q), new V3(b, hb, q), new V3(a, ha, q), north);
                }
                else wall.Quad(new V3(a, la, q), new V3(b, lb, q), new V3(b, hb, q), new V3(a, ha, q), north);
            }
            // One round pane, a hand wider than its opening: from below no sky shows past its edge.
            for (int i = 0; i < 40; i += 2)
            {
                Func<int, V3> G = k => new V3((rose + .3) * Math.Cos(Math.PI * k / 20), roseY + (rose + .3) * Math.Sin(Math.PI * k / 20), NaveSouth - .4);
                glass.Quad(new V3(0, roseY, NaveSouth - .4), G(i), G(i + 1), G(i + 2), north);
            }
            Hoop(gold, wall, roseY, NaveSouth, rose, rose + .55, .3);
            Hoop(bars, null, roseY, NaveSouth - .3, 1.5, 1.72, .12);
            Hoop(bars, null, roseY, NaveSouth - .3, 3.5, 3.66, .1);
            for (int i = 0; i < 12; i++)
            {
                double f = Math.PI * i / 6, c = Math.Cos(f), w = Math.Sin(f);
                Func<double, double, V3> R = (r, o) => new V3(r * c - o * w, roseY + r * w + o * c, NaveSouth - .22);
                bars.Quad(R(1.6, -.07), R(rose, -.07), R(rose, .07), R(1.6, .07), north);
            }
            // The foyer's arch seen from the nave: a stone roll and a gold line round it.
            Rib(wall, gold, Foyer, NaveSouth + .15, .5, .5, 24);
            Rib(wall, gold, Porch, FoyerSouth + .15, .4, .35, 20);
            // Over the entrance, seen from the foyer; at the porch's front; behind the clock gate (both ways); at the exit.
            End(wall, FoyerSouth, Foyer, PorchWall - .1, north, PorchHalf, x => Porch.Height(x));
            End(wall, PorchSouth, Porch, 6.5, north, 0, null);
            End(wall, PorchSouth - .02, Porch, 6.5, new V3(0, 0, -1), 0, null);
            // Behind the clock gate's front only as high as it stands (both ways), open over it; where the high barrel ends.
            for (int way = -1; way <= 1; way += 2)
            {
                var gx = new[] { -GateHalf, -6, 0, 6, GateHalf };
                for (int i = 0; i + 1 < gx.Length; i++)
                    wall.Quad(new V3(gx[i], 21.6, GateNorth + way * .02), new V3(gx[i + 1], 21.6, GateNorth + way * .02),
                        new V3(gx[i + 1], BehindGate(gx[i + 1]), GateNorth + way * .02), new V3(gx[i], BehindGate(gx[i]), GateNorth + way * .02), new V3(0, 0, way));
                for (int i = 0; way > 0 && i + 1 < gx.Length; i++)   // its thin top
                    wall.Quad(new V3(gx[i], BehindGate(gx[i]), GateNorth - .02), new V3(gx[i + 1], BehindGate(gx[i + 1]), GateNorth - .02),
                        new V3(gx[i + 1], BehindGate(gx[i + 1]), GateNorth + .02), new V3(gx[i], BehindGate(gx[i]), GateNorth + .02), new V3(0, 1, 0));
            }
            End(wall, HighNorth, Gate, RunSpring, new V3(0, 0, -1), RunHalf, x => Run.Height(x));
            BuildStep(s.New("Hall step mouldings", Kind.Stone), gold);
            // The gallery's own end stands apart: where a court follows (R1178, SectionCourt), the barrel runs on into it.
            var last = s.New(GalleryEnd, Kind.Stone, true);
            End(last, RunNorth, Run, 21.5, new V3(0, 0, -1), 0, null);
            End(last, RunNorth + .02, Run, 21.5, north, 0, null);
        }

        // What the two bare walls of the high bays carry: the one where the ceiling steps down to the gallery (faces the
        // balcony, in full view of whoever rides an eagle in) a moulding round the arch, a gold line under the barrel and a
        // great rosette between them; the clock gate's back a gold line along its slopes and a small rosette.
        // All of it lies outside the gallery's arch and less than .35 m off the walls: the eagles' way keeps its room.
        static void BuildStep(Part wall, Part gold)
        {
            var south = new V3(0, 0, -1);
            Collar(wall, gold, Run, HighNorth, -1, .1, .75, .3);
            Collar(gold, null, Run, HighNorth, -1, 1.0, 1.12, .05);
            const double y = 30.6, r = 2.5;
            Hoop(gold, wall, y, HighNorth, r, r + .3, .22, -1);
            Hoop(wall, null, y, HighNorth, r - .5, r, .12, -1);
            Hoop(gold, null, y, HighNorth, r - .62, r - .5, .1, -1);
            Flower(gold, new V3(0, y, HighNorth - .04), south, new V3(1, 0, 0), new V3(0, 1, 0), 1.55);
            for (int side = -1; side <= 1; side += 2)
            {
                // a gold line round what is left of the wall on each side: under the barrel, and down beside the arch
                const int n = 16;
                for (int i = 0; i < n; i++)
                {
                    double a = 8 + 74.0 * i / n, e = 8 + 74.0 * (i + 1) / n;
                    V3 o = south * .05;
                    gold.Quad(Gate.At(side, a, HighNorth, .75) + o, Gate.At(side, e, HighNorth, .75) + o, Gate.At(side, e, HighNorth, .87) + o, Gate.At(side, a, HighNorth, .87) + o, south);
                }
                // the gate's back
                double x0 = side * 5.6, z = GateNorth + .06;
                var north = new V3(0, 0, 1);
                gold.Quad(new V3(x0, 24.35, z), new V3(0, 27.4, z), new V3(0, 27.26, z), new V3(x0, 24.21, z), north);
                gold.Quad(new V3(side * 9.1, 24.35, z), new V3(x0, 24.35, z), new V3(x0, 24.21, z), new V3(side * 9.1, 24.21, z), north);
                gold.Quad(new V3(side * 9.1, 22.5, z), new V3(0, 22.5, z), new V3(0, 22.36, z), new V3(side * 9.1, 22.36, z), north);
                gold.Quad(new V3(side * 9.1, 22.5, z), new V3(side * 9.1, 24.21, z), new V3(side * 8.96, 24.21, z), new V3(side * 8.96, 22.5, z), north);
            }
            Hoop(gold, wall, 24.6, GateNorth + .02, 1.25, 1.42, .1);
            Flower(gold, new V3(0, 24.6, GateNorth + .06), new V3(0, 0, 1), new V3(1, 0, 0), new V3(0, 1, 0), .95);
        }

        // A flat moulding on the wall at z round a barrel's arch, from r0 to r1 outside it, its two edges closed.
        static void Collar(Part face, Part edge, Barrel b, double z, int way, double r0, double r1, double proud)
        {
            const int n = 24;
            var toward = new V3(0, 0, way);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < n; i++)
                {
                    double t0 = 90.0 * i / n, t1 = 90.0 * (i + 1) / n;
                    Func<double, double, double, V3> P = (t, r, d) => b.At(side, t, z + way * d, -r);
                    var into = b.In(side, (t0 + t1) * .5);
                    face.Quad(P(t0, r0, proud), P(t1, r0, proud), P(t1, r1, proud), P(t0, r1, proud), toward);
                    face.Quad(P(t0, r0, 0), P(t1, r0, 0), P(t1, r0, proud), P(t0, r0, proud), into);
                    face.Quad(P(t0, r1, 0), P(t1, r1, 0), P(t1, r1, proud), P(t0, r1, proud), into * -1);
                    if (edge == null) continue;
                    double g = r0 + (r1 - r0) * .3, h = r0 + (r1 - r0) * .5;
                    edge.Quad(P(t0, g, proud + .03), P(t1, g, proud + .03), P(t1, h, proud + .03), P(t0, h, proud + .03), toward);
                }
        }

        // The clock gate's outline from behind: its pediment's slopes over |x| < 6, its cornice beside them.
        static double BehindGate(double x) => Math.Abs(x) >= 6 ? 24.7 : 24.7 + 3.3 * (1 - Math.Abs(x) / 6);

        // The low walls the foyer's and the porch's barrels stand on (over the entrance's walls, 10.9 and 8.4 m high, behind
        // their finials).
        static void BuildSides(Set s)
        {
            var wall = s.New("Hall attic walls", Kind.Stone, true);
            var gold = s.New("Hall attic walls gilding", Kind.Gold);
            for (int side = -1; side <= 1; side += 2)
            {
                Attic(wall, gold, side, FoyerHalf, FoyerWall, FoyerSpring, FoyerSouth, NaveSouth);
                Attic(wall, gold, side, PorchHalf, PorchWall, PorchSpring, PorchSouth, FoyerSouth);
            }
        }

        static void Attic(Part wall, Part gold, int side, double half, double y0, double y1, double z0, double z1)
        {
            var into = new V3(-side, 0, 0);
            wall.Quad(new V3(side * half, y0, z0), new V3(side * half, y0, z1), new V3(side * half, y1, z1), new V3(side * half, y1, z0), into);
            double x0 = Math.Min(side * (half - .16), side * half), x1 = Math.Max(side * (half - .16), side * half);
            wall.Box(x0, x1, y1 - .22, y1 + .1, z0, z1);
            double g0 = Math.Min(side * (half - .2), side * half), g1 = Math.Max(side * (half - .2), side * half);
            gold.Box(g0, g1, y1 - .3, y1 - .22, z0, z1);
        }

        // A wall across a barrel at z from `foot` up to it; within `gapHalf` it starts at gap(x) instead.
        static void End(Part wall, double z, Barrel b, double foot, V3 toward, double gapHalf, Func<double, double> gap)
        {
            var xs = gapHalf > 0 ? Steps(-b.Half, b.Half, 32, -gapHalf, gapHalf) : Steps(-b.Half, b.Half, 32);
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double p = xs[i], q = xs[i + 1];
                bool g = gapHalf > 0 && Math.Abs((p + q) * .5) < gapHalf;
                double lp = g ? Math.Max(foot, gap(p)) : foot, lq = g ? Math.Max(foot, gap(q)) : foot;
                wall.Quad(new V3(p, lp, z), new V3(q, lq, z), new V3(q, Math.Max(lq, b.Height(q)), z), new V3(p, Math.Max(lp, b.Height(p)), z), toward);
            }
        }

        // x from a to b in n steps, passing through each of `also`.
        static List<double> Steps(double a, double b, int n, params double[] also)
        {
            var list = new List<double>(also);
            for (int i = 0; i <= n; i++)
            {
                // closer together at the two ends, where a barrel is steep
                double x = (a + b) * .5 - (b - a) * .5 * Math.Cos(Math.PI * i / n);
                bool near = false;
                foreach (double k in also) near |= Math.Abs(k - x) < .05;
                if (!near) list.Add(x);
            }
            list.Sort();
            return list;
        }

        // A round moulding on a wall across the hall that faces north (way 1) or south (-1).
        static void Hoop(Part face, Part reveal, double y, double z, double r0, double r1, double proud, int way = 1)
        {
            const int n = 40;
            var north = new V3(0, 0, way);
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n, b = 2 * Math.PI * (i + 1) / n;
                Func<double, double, double, V3> P = (f, r, d) => new V3(r * Math.Cos(f), y + r * Math.Sin(f), z + d * way);
                var outward = new V3(Math.Cos((a + b) / 2), Math.Sin((a + b) / 2), 0);
                face.Quad(P(a, r0, proud), P(b, r0, proud), P(b, r1, proud), P(a, r1, proud), north);
                face.Quad(P(a, r1, 0), P(b, r1, 0), P(b, r1, proud), P(a, r1, proud), outward);
                face.Quad(P(a, r0, reveal != null ? 0 : -.05), P(b, r0, reveal != null ? 0 : -.05), P(b, r0, proud), P(a, r0, proud), outward * -1);
                if (reveal != null) reveal.Quad(P(a, r0, -.4), P(b, r0, -.4), P(b, r0, 0), P(a, r0, 0), outward * -1);
            }
        }

        static void Level(Part p, double x0, double x1, double z0, double z1, double y) =>
            p.Quad(new V3(x0, y, z0), new V3(x1, y, z0), new V3(x1, y, z1), new V3(x0, y, z1), Down);

        // The upright rim of a skylight, facing in, and its gold border underneath.
        static void Rim(Part p, double x0, double x1, double z0, double z1, double y, double up)
        {
            p.Quad(new V3(x0, y, z0), new V3(x0, y, z1), new V3(x0, y + up, z1), new V3(x0, y + up, z0), new V3(1, 0, 0));
            p.Quad(new V3(x1, y, z0), new V3(x1, y, z1), new V3(x1, y + up, z1), new V3(x1, y + up, z0), new V3(-1, 0, 0));
            p.Quad(new V3(x0, y, z0), new V3(x1, y, z0), new V3(x1, y + up, z0), new V3(x0, y + up, z0), new V3(0, 0, 1));
            p.Quad(new V3(x0, y, z1), new V3(x1, y, z1), new V3(x1, y + up, z1), new V3(x0, y + up, z1), new V3(0, 0, -1));
            const double w = .28;
            Level(p, x0 - w, x1 + w, z0 - w, z0, y - .04);
            Level(p, x0 - w, x1 + w, z1, z1 + w, y - .04);
            Level(p, x0 - w, x0, z0, z1, y - .04);
            Level(p, x1, x1 + w, z0, z1, y - .04);
        }

        // The barrel's skin on one side, t0 .. t1 degrees up from its foot.
        static void Curve(Part p, Barrel b, int side, double t0, double t1, double z0, double z1, int n, int m)
        {
            var g = new V3[n + 1, m + 1];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= m; j++) g[i, j] = b.At(side, t0 + (t1 - t0) * i / n, z0 + (z1 - z0) * j / m);
            p.Sheet(g, q => new V3(0, b.Foot - b.Rise, q.Z) - q);
        }

        // A rib across the barrel at z: stone with its two cut corners gilded, as the dome's lattice has them.
        static void Rib(Part stone, Part gold, Barrel b, double z, double width, double depth, int n, double top = 90)
        {
            double h = width * .5, c = width * .2;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < n; i++)
                {
                    double t0 = top * i / n, t1 = top * (i + 1) / n;
                    V3 n0 = b.In(side, t0), n1 = b.In(side, t1), p0 = b.At(side, t0, z), p1 = b.At(side, t1, z);
                    Action<Part, double, double, double, double, V3> Strip = (p, za, da, zb, db, toward) =>
                        p.Quad(p0 + n0 * da + new V3(0, 0, za), p1 + n1 * da + new V3(0, 0, za), p1 + n1 * db + new V3(0, 0, zb), p0 + n0 * db + new V3(0, 0, zb), toward);
                    Strip(stone, -h, -.05, -h, depth - c, new V3(0, 0, -1));
                    Strip(gold, -h, depth - c, -h + c, depth, n0 + new V3(0, 0, -1));
                    Strip(stone, -h + c, depth, h - c, depth, n0);
                    Strip(gold, h - c, depth, h, depth - c, n0 + new V3(0, 0, 1));
                    Strip(stone, h, depth - c, h, -.05, new V3(0, 0, 1));
                }
            if (b.Flat <= 0 || top < 90) return;
            // on across the flat
            double y = b.Foot + b.Rise;
            Action<Part, double, double, double, double, V3> Across = (p, za, da, zb, db, toward) =>
                p.Quad(new V3(-b.Flat, y - da, z + za), new V3(b.Flat, y - da, z + za), new V3(b.Flat, y - db, z + zb), new V3(-b.Flat, y - db, z + zb), toward);
            Across(stone, -h, -.05, -h, depth - c, new V3(0, 0, -1));
            Across(gold, -h, depth - c, -h + c, depth, new V3(0, -1, -1));
            Across(stone, -h + c, depth, h - c, depth, Down);
            Across(gold, h - c, depth, h, depth - c, new V3(0, -1, 1));
            Across(stone, h, depth - c, h, -.05, new V3(0, 0, 1));
        }

        // A rib along the barrel at t degrees, a gold bead down its middle.
        static void Purlin(Part stone, Part gold, Barrel b, int side, double t, double z0, double z1, double width, double depth)
        {
            V3 at = b.At(side, t, 0), into = b.In(side, t), across = new V3(into.Y, -into.X, 0), h = across * (width * .5);
            V3 a = new V3(0, 0, z0), e = new V3(0, 0, z1);
            V3 l0 = at - h - into * .1, l1 = at - h + into * depth, r1 = at + h + into * depth, r0 = at + h - into * .1;
            stone.Quad(l0 + a, l0 + e, l1 + e, l1 + a, across * -1);
            stone.Quad(l1 + a, l1 + e, r1 + e, r1 + a, into);
            stone.Quad(r1 + a, r1 + e, r0 + e, r0 + a, across);
            stone.Quad(l0 + a, l1 + a, r1 + a, r0 + a, new V3(0, 0, -1));   // its south end (at the gallery's mouth no rib covers it)
            V3 g = across * (width * .16), d = into * (depth + .06);
            gold.Quad(at - g + d + a, at - g + d + e, at + g + d + e, at + g + d + a, into);
        }

        // A gold frame lying on the skin round one panel.
        static void Frame(Part gold, Barrel b, int side, double t0, double t1, double z0, double z1, int n, double w)
        {
            const double lift = .09;
            double dt = w / Math.Max(1, b.At(side, t1, 0).Equals(b.At(side, t0, 0)) ? 1 : (b.At(side, t1, 0) - b.At(side, t0, 0)).Length) * (t1 - t0);
            Action<double, double> Bent = (za, zb) =>
            {
                for (int i = 0; i < n; i++)
                {
                    double a = t0 + (t1 - t0) * i / n, c = t0 + (t1 - t0) * (i + 1) / n;
                    gold.Quad(b.At(side, a, za, lift), b.At(side, c, za, lift), b.At(side, c, zb, lift), b.At(side, a, zb, lift), b.In(side, a));
                }
            };
            Bent(z0, z0 + w);
            Bent(z1 - w, z1);
            gold.Quad(b.At(side, t0, z0, lift), b.At(side, t0 + dt, z0, lift), b.At(side, t0 + dt, z1, lift), b.At(side, t0, z1, lift), b.In(side, t0));
            gold.Quad(b.At(side, t1 - dt, z0, lift), b.At(side, t1, z0, lift), b.At(side, t1, z1, lift), b.At(side, t1 - dt, z1, lift), b.In(side, t1));
        }

        // A gold flower in a panel's middle: eight petals round a raised boss.
        static void Rosette(Part gold, Barrel b, int side, double t, double z, double r)
        {
            var into = b.In(side, t);
            Flower(gold, b.At(side, t, z, .05), into, new V3(0, 0, 1), new V3(into.Y, -into.X, 0), r);
        }

        static void Flower(Part gold, V3 at, V3 into, V3 u, V3 v, double r)
        {
            Func<double, double, double, V3> P = (f, q, d) => at + u * (q * Math.Cos(f)) + v * (q * Math.Sin(f)) + into * d;
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * i / 4, h = Math.PI / 8;
                gold.Quad(P(a, r * .28, .16), P(a - h * .8, r * .68, .14), P(a, r, .02), P(a + h * .8, r * .68, .14), into);
                gold.Quad(P(a - h, r * .28, .16), P(a + h, r * .28, .16), P(a + h, .01, .3), P(a - h, .01, .3), into);
            }
        }

        // ------------------------------------------------------------------ the landing's parapet (R1177)

        public const double LandingFloor = 8, ParapetHeight = 1.7;

        // What closes the landing's right side (x0, x1, z0, z1): a podium beside the stair's head, too high to climb, and a
        // wall from it across the landing, open only at the west end - so the way up goes round by the left.
        public static readonly double[] Podium = { 8.05, 14.0, 51.15, 57.7 }, Wall = { -6.0, 8.05, 57.0, 57.7 };

        public static List<Part> Parapet()
        {
            var s = new Set();
            var stone = s.New("Landing parapet", Kind.Stone);
            var gold = s.New("Landing parapet gilding", Kind.Gold);
            // (drawn .1 m behind the stair's newel post at its corner)
            Block(stone, gold, new[] { Podium[0], Podium[1], Podium[2] + .1, Podium[3] });
            Block(stone, gold, Wall);
            double z = (Wall[2] + Wall[3]) * .5;
            const int n = 5;
            for (int i = 0; i < n; i++) Pier(stone, gold, Wall[0] + .32 + (Wall[1] - Wall[0]) * i / n, z, i == 0);
            Pier(stone, gold, Podium[0] + .3, z, true);
            // No pier at the podium's south-west corner: the stair's own newel post stands there.
            Rubble(s);
            return s.Parts;
        }

        // A block of parapet: a plinth, a panelled face with gold frames, a gold line and a cap.
        static void Block(Part stone, Part gold, double[] r)
        {
            const double y = LandingFloor;
            Action<Part, double, double, double> Course = (p, y0, y1, grow) =>
                p.Box(r[0] - grow, r[1] + grow, y + y0, y + y1, r[2] - grow, r[3] + grow);
            Course(stone, 0, .26, .05);
            Course(gold, .26, .31, .02);
            Course(stone, .31, 1.42, -.08);
            Course(gold, 1.43, 1.52, 0);
            Course(stone, 1.5, ParapetHeight, .07);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                double from = alongX ? r[0] : r[2], to = alongX ? r[1] : r[3], len = to - from;
                if (len < 2) continue;
                double way = side % 2 == 0 ? -1 : 1, face = side == 0 ? r[2] + .08 : side == 1 ? r[3] - .08 : side == 2 ? r[0] + .08 : r[1] - .08;
                double d0 = Math.Min(face, face + way * .03), d1 = Math.Max(face, face + way * .03);
                Action<double, double, double, double> Bar = (p0, p1, y0, y1) =>
                {
                    if (alongX) gold.Box(p0, p1, y + y0, y + y1, d0, d1);
                    else gold.Box(d0, d1, y + y0, y + y1, p0, p1);
                };
                int n = Math.Max(1, (int)Math.Round(len / 2.81));
                for (int i = 0; i < n; i++)
                {
                    double a = from + len * i / n + .85, e = from + len * (i + 1) / n - .25;
                    Bar(a, e, .5, .56); Bar(a, e, 1.17, 1.23); Bar(a, a + .06, .56, 1.17); Bar(e - .06, e, .56, 1.17);
                }
            }
        }

        // What the fallen chandelier broke out of the podium's top and lost itself: stone, crystals and gold, thickest under
        // it (in the podium's shade its own shadow does not show, and it seemed to float). Only looked at: no one gets up here.
        static void Rubble(Set s)
        {
            var stone = s.New("Fallen chandelier rubble", Kind.Web);
            var glass = s.New("Fallen chandelier crystals", Kind.Crystal);
            var gold = s.New("Fallen chandelier splinters", Kind.Gold);
            var random = new Random(1177);
            double cx = (Podium[0] + Podium[1]) * .5, cz = (Podium[2] + Podium[3]) * .5, y = LandingFloor + ParapetHeight;
            for (int i = 0; i < 150; i++)
            {
                double f = random.NextDouble() * 2 * Math.PI, k = Math.Sqrt(random.NextDouble()), reach = i < 90 ? 1.9 : 2.65;
                var at = new V3(cx + Math.Cos(f) * k * reach, y, cz + Math.Sin(f) * k * reach);
                double pick = random.NextDouble();
                double size = i < 90 ? .09 + .36 * pick * pick * (1.3 - k) : .05 + .08 * random.NextDouble();
                Shard(i < 90 ? stone : i % 3 == 0 ? gold : glass, at, size, random);
            }
        }

        // A splinter lying on the ground: a crooked six-cornered lump, half sunk.
        static void Shard(Part p, V3 at, double size, Random random)
        {
            Func<double, double> Near = v => v * (.65 + .7 * random.NextDouble());
            double turn = random.NextDouble() * Math.PI;
            V3 u = new V3(Math.Cos(turn), 0, Math.Sin(turn)), w = new V3(-Math.Sin(turn), 0, Math.Cos(turn)), up = new V3(0, 1, 0);
            V3 a = at + u * Near(size), b = at + w * Near(size * .8), c = at - u * Near(size), d = at - w * Near(size * .8);
            // from flat slabs to blocks, broad on top, so that they do not read as pyramids
            double tall = size * (.3 + .6 * random.NextDouble());
            V3 t0 = at + u * (size * .7) + w * Near(size * .15) + up * Near(tall), t1 = at - u * (size * .6) - w * Near(size * .15) + up * Near(tall * .8);
            Action<V3, V3, V3, V3> Face = (i, j, k, l) => p.Quad(i, j, k, l, (i + j + k + l) * .25 - at);
            Face(a, b, t0, a); Face(b, c, t1, t0); Face(c, d, t1, c); Face(d, a, t0, t1);
        }

        static void Pier(Part stone, Part gold, double x, double z, bool end)
        {
            const double y = LandingFloor;
            Action<Part, double, double, double> B = (p, h, y0, y1) => p.Box(x - h, x + h, y + y0, y + y1, z - h, z + h);
            B(stone, .45, 0, .32);
            B(stone, .37, .32, 1.62);
            B(gold, .4, 1.4, 1.48);
            B(stone, .46, 1.62, 1.86);
            if (!end) return;
            B(gold, .2, 1.86, 1.94);
            Ball(gold, new V3(x, y + 2.18, z), .27);
        }

        static void Ball(Part p, V3 c, double r)
        {
            const int n = 14, m = 8;
            var g = new V3[n + 1, m + 1];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= m; j++)
                {
                    double a = 2 * Math.PI * i / n, e = -Math.PI / 2 + Math.PI * j / m;
                    g[i, j] = c + new V3(Math.Cos(e) * Math.Cos(a), Math.Sin(e), Math.Cos(e) * Math.Sin(a)) * r;
                }
            p.Sheet(g, q => q - c);
        }
    }
}

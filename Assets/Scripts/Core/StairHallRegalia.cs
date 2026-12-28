using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The grand stair hall dressed for the queen's reception (R1191; the user, 12-25: "대계단 샹들리에 낙하 구간부터
    // 오징어게임 다리까지 장애물 기획은 좋은데, 외관상 어색한 부분이 좀 있어"). Numbers only, as StairHallVault: section frame
    // (x east, y up, z north), metres. Nothing here is a collider: every hit, step and fall stays as it was.
    //
    //   Spiral   what carries the way that climbs round the hall ("바닥만 덩그러니 있어서 외관상 이상해"): an arcade under the
    //            curving stair, piers under the floating stones, a bridge of arches under the north landing, fans under the
    //            dive landings, and ribs springing from the dais's drum, the stair's great newel, under the rest; cornices
    //            along every edge
    public static partial class StairHallRegalia
    {
        // ------------------------------------------------------------------ the way's floors (GrandStairHallBuilder's; keep in step)

        // A floor of the spiral: from angle A to B rising YA to YB, In metres inside and Out outside its middle line (or to
        // the wall), Thick deep. The model's goes PastA and PastB degrees on over its two ends (15 to 17 cm).
        public sealed class Deck
        {
            public string Name;
            public double A, B, YA, YB, In, Out, Thick, PastA, PastB;
            public double From => A - PastA;
            public double To => B + PastB;
            public bool ToWall;
            public double Top(double phi) => YA + (YB - YA) * Math.Max(0, Math.Min(1, (phi - A) / (B - A)));
            public double Under(double phi) => Top(phi) - Thick;
            // Its drawn edges (the model's: 3.5 cm past the walked ones).
            public double Inner(double phi) => StairHallEasyRules.SpiralRadius(phi) - In - .035;
            public double Outer(double phi) => ToWall ? 31 : StairHallEasyRules.SpiralRadius(phi) + Out + .02;
        }

        public static readonly Deck Curving = new Deck { Name = "curving stair", A = 297, B = 372, YA = 8, YB = 10, In = 2.25, ToWall = true, Thick = 1.2, PastA = .32, PastB = .37 };
        public static readonly Deck North = new Deck { Name = "north landing", A = 440, B = 482, YA = 11.5, YB = 11.5, In = 2.5, Out = 2.5, Thick = .6, PastA = .42, PastB = .46 };
        public static readonly Deck[] Dives =
        {
            new Deck { Name = "dive landing 1", A = 500, B = 522, YA = 14, YB = 14, In = 1.5, Out = 1.5, Thick = .6, PastA = .45, PastB = .47 },
            new Deck { Name = "dive landing 2", A = 533.1, B = 548, YA = 14, YB = 14, In = 1.5, Out = 1.5, Thick = .6, PastA = .49, PastB = .51 },
            new Deck { Name = "dive landing 3", A = 560.3, B = 575, YA = 14, YB = 14, In = 1.5, Out = 1.5, Thick = .6, PastA = .53, PastB = .55 },
        };
        public static readonly Deck Windy = new Deck { Name = "windy way", A = 575, B = 640, YA = 14, YB = 14.8, In = 1.5, Out = 1.5, Thick = .6, PastA = .55, PastB = .67 };
        public static readonly Deck Last = new Deck { Name = "last stair", A = 640, B = 717, YA = 14.8, YB = 16, In = 1.75, Out = 1.75, Thick = 1.2, PastA = .7, PastB = .95 };

        public const double HallFloor = -4, DrumRadius = 8, DaisTop = 16;

        static V3 Polar(double phi, double r, double y)
        {
            double a = phi * Math.PI / 180;
            return new V3(StairHallEasyRules.HubX + r * Math.Cos(a), y, StairHallEasyRules.HubZ + r * Math.Sin(a));
        }

        static V3 Out(double phi) { double a = phi * Math.PI / 180; return new V3(Math.Cos(a), 0, Math.Sin(a)); }
        static V3 On(double phi) { double a = phi * Math.PI / 180; return new V3(-Math.Sin(a), 0, Math.Cos(a)); }
        static readonly V3 Up = new V3(0, 1, 0), Down = new V3(0, -1, 0);

        sealed class Set
        {
            public readonly List<Part> Parts = new List<Part>();
            public Part New(string name, Kind kind)
            {
                var p = new Part { Name = name, Kind = kind };
                Parts.Add(p);
                return p;
            }
        }

        // ------------------------------------------------------------------ what carries the spiral

        public static List<Part> Spiral()
        {
            var s = new Set();
            CurvingArcade(s);
            NorthBridge(s);
            DiveFans(s);
            DrumRibs(s);
            StoneCollars(s);
            Cornices(s);
            Openings(s);
            return s.Parts;
        }

        // ------------------------------------------------------------------ the floors' edges

        // A moulded cornice along every open edge of the way, 12 cm under it (the hall's floor mouldings' measure) and up to
        // 17 cm out: a gilt bead, on the two stairs a frieze with roundels like the royal balcony's. Over a gap it stands out
        // half as far: the gap must look as wide as it is. Its top and its foot run on under the floor: JY's floors (R1197) are laid
        // of straight pieces, whose edges lie up to 16 cm further in than the walked one, and there one looked into it from above.
        //
        // No railing on it, nor on the landing, the dais and the balcony's front, not even one without a collider (R1191 had
        // velvet ropes there; the user, 12-27: "유리 다리까지 올라가는 길에 난간이 생긴거는 반대야 난간이 없어야 서로 밀고 다이빙하는
        // 상황이 연출 돼"). What makes the floors part of the hall is under their edges.
        public const double EndOut = .5;
        const double InUnder = .22;

        static readonly double[] Slim =
            { -InUnder, -.52, -InUnder, -.63, .015, -.63, .035, -.6, .035, -.55, .055, -.52, .06, -.47, .09, -.4, .135, -.34, .15, -.31, .15, -.25, .17, -.23, .17, -.17, .13, -.14, -InUnder, -.11 };
        static readonly double[] Deep =
            { -InUnder, -1.12, -InUnder, -1.23, .03, -1.23, .07, -1.19, .07, -1.1, .045, -1.06, .02, -1.05, .02, -.56, .04, -.54, .055, -.5, .06, -.46, .09, -.4, .135, -.34, .15, -.31, .15, -.25, .17, -.23, .17, -.17, .13, -.14, -InUnder, -.11 };

        static readonly double[] CorniceBead = { .15, -.315, .168, -.3, .175, -.28, .168, -.26, .15, -.245 };

        static void Cornices(Set s)
        {
            var stone = s.New("Hall cornices", Kind.Stone);
            var gold = s.New("Hall cornices gilding", Kind.Gold);
            var dark = s.New("Hall cornice roundels", Kind.Porphyry);
            // the curving stair: its inner edge and its free end
            var way = new List<Frame>();
            Edge(way, Curving, -1, Curving.A + .4, EndOf(Curving, 1));
            End(way, Curving, 1, -1, true);
            way.Add(Halved(Polar(EndOf(Curving, 1), 31.2, 10), On(EndOf(Curving, 1))));
            Run(stone, gold, way, Deep, false);
            for (double phi = 301.2; phi < 371; phi += 71.9 / 24) Roundel(gold, dark, Curving, -1, phi, -.8, .16);
            Run(stone, gold, Round(North), Slim, true);
            Run(stone, gold, Round(Dives[0]), Slim, true);
            Run(stone, gold, Round(Dives[1]), Slim, true);
            // the third dive landing and the windy way are one floor
            for (int side = -1; side <= 1; side += 2)
            {
                way = new List<Frame>();
                var d = Dives[2];
                double end = EndOf(d, -1);
                way.Add(Halved(Polar(end, StairHallEasyRules.SpiralRadius(end), 14), On(end) * -1));
                End(way, d, -1, side, false);
                Edge(way, d, side, end, d.B - .01);
                Edge(way, Windy, side, Windy.A, Windy.B + .1);
                Run(stone, gold, way, Slim, false);
                // the last stair, broader and deeper, down to the dais
                way = new List<Frame>();
                d = Last;
                end = EndOf(d, -1);
                way.Add(Halved(Polar(end, StairHallEasyRules.SpiralRadius(end) + side * 1.4, 14.8), On(end) * -1));
                End(way, d, -1, side, false);
                Edge(way, d, side, end, EndOf(d, 1));
                if (side > 0)
                {
                    // nobody jumps from here: the end's moulding is as broad as the side's
                    End(way, d, 1, 1, true, 1);
                    way.Add(new Frame(Polar(EndOf(d, 1), 8.2, 16), On(EndOf(d, 1)), Up));
                }
                Run(stone, gold, way, Deep, false);
                double step = side < 0 ? 77.0 / 9 : 77.0 / 12;
                for (double phi = 640 + step * .5; phi < (side < 0 ? 705 : 717); phi += step) Roundel(gold, dark, Last, side, phi, -.8, .16);
            }
            Doorstep(stone, gold);
            // JY's balcony ends in a bare edge of its marble, black where nothing lights it
            Raised(stone, Flat(new V3(0, 0, 121.004), HallMason.Z * -1), -8.02, 8.02, 15.955, DaisTop, -Rooted, .02);
        }

        // The doorstep between the last stair and the dais as it is drawn: JY's plate of marble (R1197), three centimetres thick and
        // square to the hall, over the walked one (GrandStairHallBuilder's "Onto the dais"), which lies seven degrees off it.
        public const double StepEast = 10.229, StepSouth = 89.565, StepNorth = 93.342;
        const double StepThick = .57;

        // What makes the plate a step: a border round its inlay, flush with it, a riser under that before its three open sides, down to the
        // stair it lies over or behind the cornice where it stands free (the plate's own edge is black there), and its underside. The
        // border lies over what comes up at the plate's edge: the rims of JY's slabs, and the gilt nose of the stair.
        static void Doorstep(Part stone, Part gold)
        {
            V3 x = HallMason.X, z = HallMason.Z;
            const double stair = .26, out_ = .015, worn = .003;
            // round its free corner into the stair's end; and from the dais to the stair
            var way = new List<Frame> { new Frame(new V3(7.7, DaisTop, StepNorth), z, Up) };
            HallMason.Corner(way, new V3(StepEast, DaisTop, StepNorth), z, x);
            way.Add(new Frame(new V3(StepEast, DaisTop, 91.72), x, Up));
            Run(stone, gold, way, Slim, false);
            Run(stone, gold, new List<Frame> { new Frame(new V3(7.45, DaisTop, StepSouth), z * -1, Up), new Frame(new V3(8.5, DaisTop, StepSouth), z * -1, Up) }, Slim, false, true);
            Around(stone, worn - out_, InlayEdge);
            way = new List<Frame> { new Frame(OnRing(StepNorth), z, Up) };
            HallMason.Corner(way, new V3(StepEast, DaisTop, StepNorth), z, x);
            HallMason.Corner(way, new V3(StepEast, DaisTop, StepSouth), x, z * -1);
            way.Add(new Frame(OnRing(StepSouth), z * -1, Up));
            HallMason.Sweep(stone, way, new[] { out_, -stair, out_, StepInlay - worn, out_ - worn, StepInlay });
            HallMason.Slab4(stone, new V3(8.875, DaisTop - .628, 92.385), x * 1.175, z * .785, Down);
            HallMason.Slab4(stone, new V3(8, DaisTop - .628, 90.67), x * .5, z * .93, Down);
        }

        static void Run(Part stone, Part gold, List<Frame> way, double[] line, bool loop, bool ends = false)
        {
            HallMason.Sweep(stone, way, line, loop, 38, ends);
            HallMason.Sweep(gold, way, CorniceBead, loop, 70, ends);
        }

        // A floor's edge as a way, a frame every 2 degrees and a half.
        static void Edge(List<Frame> way, Deck d, int side, double a, double b)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(b - a) / 2.5));
            for (int i = 0; i <= n; i++)
            {
                double phi = a + (b - a) * i / n;
                way.Add(new Frame(Polar(phi, side < 0 ? d.Inner(phi) : d.Outer(phi), d.Top(phi)), Out(phi) * side, Up));
            }
        }

        // All round a floor with two free ends.
        static List<Frame> Round(Deck d)
        {
            var way = new List<Frame>();
            Edge(way, d, -1, EndOf(d, -1), EndOf(d, 1));
            End(way, d, 1, -1, true);
            End(way, d, 1, 1, false);
            Edge(way, d, 1, EndOf(d, 1), EndOf(d, -1));
            End(way, d, -1, 1, true);
            End(way, d, -1, -1, false);
            return way;
        }

        // Where a floor's far (1) or near (-1) end is drawn, and a centimetre on; the curving stair's, broad and seen from
        // far across the hall, nearly three, so that its frieze never flickers with the end behind it.
        static double EndOf(Deck d, int end)
        {
            double phi = end > 0 ? d.To : d.From;
            return phi + end * (d == Curving ? .027 : .012) / StairHallEasyRules.SpiralRadius(phi) * 180 / Math.PI;
        }

        // The corner between a floor's end and its inner (-1) or outer (1) edge, coming along the edge or along the end.
        static void End(List<Frame> way, Deck d, int end, int side, bool fromEdge, double k = EndOut)
        {
            double phi = EndOf(d, end);
            V3 at = Polar(phi, side < 0 ? d.Inner(phi) : d.Outer(phi), d.Top(phi)), edge = Out(phi) * side, over = On(phi) * end;
            if (fromEdge) HallMason.Corner(way, at, edge, over, 1, k);
            else HallMason.Corner(way, at, over, edge, k, 1);
        }

        static Frame Halved(V3 at, V3 o) => new Frame(at, o * EndOut, Up, o * (1 / EndOut));

        // The balcony's roundel: a dark red stone in a gilt ring, a gilt boss in its middle.
        static void Roundel(Part gold, Part dark, Deck d, int side, double phi, double down, double r)
        {
            V3 o = Out(phi) * side;
            Roundel(gold, dark, Polar(phi, side < 0 ? d.Inner(phi) : d.Outer(phi), d.Top(phi) + down) + o * .015, o, On(phi), Up, r);
        }

        static void Roundel(Part gold, Part dark, V3 at, V3 o, V3 u, V3 v, double r)
        {
            HallMason.Lathe(dark, at, u, o, v, new[] { r * .95, 0, r * .8, .02, 0, .03 }, 16, 10);
            HallMason.Lathe(gold, at, u, o, v, HallMason.Arc(r, 0, r * .2, .045, 0, 180, 5), 16, 80);
            HallMason.Lathe(gold, at, u, o, v, new[] { r * .34, .02, r * .3, .05, r * .15, .075, 0, .08 }, 8, 80);
        }

        // The curving stair on an arcade along its inner edge, seen from the landing and from every loop above it; under it
        // a beam from each column back to the wall.
        static void CurvingArcade(Set s)
        {
            var stone = s.New("Hall arcade", Kind.Stone);
            var gold = s.New("Hall arcade gilding", Kind.Gold);
            var dark = s.New("Hall arcade roundels", Kind.Porphyry);
            const int bays = 8;
            var at = new double[bays + 1];
            for (int i = 0; i <= bays; i++) at[i] = 299.2 + (371.1 - 299.2) * i / bays;
            Arcade(stone, gold, dark, Below(Curving, -1, .5), at, 1.6, .74, .38);
            for (int i = 0; i <= bays; i++)
            {
                double phi = at[i], y = Curving.Under(phi) + .02, r0 = Curving.Inner(phi) + .5;
                V3 o = Out(phi), t = On(phi), mid = Polar(phi, (r0 + 31) * .5, y - .24);
                HallMason.Block(stone, mid, o * ((31 - r0) * .5), t * .26, Up * .24);
            }
            // The free end over the stones: an arch from the last column to the wall.
            CrossArch(stone, gold, Curving.B - .35, Curving.Inner(372) + 1.2, 30.9, Curving.Under(372) + .02, 1.5, .5, true);
        }

        // The north landing on two rows of columns: three arches each way, a bridge under the glass stones.
        static void NorthBridge(Set s)
        {
            var stone = s.New("Hall bridge", Kind.Stone);
            var gold = s.New("Hall bridge gilding", Kind.Gold);
            var dark = s.New("Hall bridge roundels", Kind.Porphyry);
            var at = new[] { 441.6, 454.6, 467.6, 480.4 };
            Arcade(stone, gold, dark, Below(North, -1, .45), at, 1.55, .68, .35);
            Arcade(stone, gold, dark, Below(North, 1, .45), at, 1.55, .68, .35);
            for (int i = 0; i < at.Length; i++)
            {
                double r0 = North.Inner(at[i]) + 1.13, r1 = North.Outer(at[i]) - 1.13;
                CrossArch(stone, gold, at[i] + (i == 0 ? -.8 : i == 3 ? .8 : 0), r0, r1, North.Under(at[i]) + .02, 1.55, .5, i == 0 || i == 3);
            }
        }

        // An arch across the way at phi, from r0 to r1, up to `top`, `rise` high, `deep` thick along the way.
        static void CrossArch(Part stone, Part gold, double phi, double r0, double r1, double top, double rise, double deep, bool gilded)
        {
            const int n = 14;
            V3 t = On(phi), o = Out(phi);
            double crown = top - .3, foot = crown - rise, half = (r1 - r0) * .5, rm = (r0 + r1) * .5;
            Func<int, double> R = i => rm - half * Math.Cos(Math.PI * i / n);
            Func<int, double> H = i => foot + rise * Math.Sin(Math.PI * i / n);
            for (int way = -1; way <= 1; way += 2)
            {
                V3 d = t * (way * deep * .5), n0 = t * way;
                for (int i = 0; i < n; i++)
                    stone.Quad(Polar(phi, R(i), H(i)) + d, Polar(phi, R(i + 1), H(i + 1)) + d, Polar(phi, R(i + 1), top) + d, Polar(phi, R(i), top) + d, n0);
                foreach (var (inner, outer) in new[] { (r0, r0 - .3), (r1, r1 + .3) })
                    stone.Quad(Polar(phi, outer, foot) + d, Polar(phi, inner, foot) + d, Polar(phi, inner, top) + d, Polar(phi, outer, top) + d, n0);
                if (!gilded) continue;
                var ring = new List<Frame>();
                for (int i = 0; i <= n; i++)
                {
                    double a = Math.PI * i / n;
                    V3 away = (o * (-Math.Cos(a) / half) + Up * (Math.Sin(a) / rise)).Unit;
                    ring.Add(new Frame(Polar(phi, R(i), H(i)) + d, n0, away));
                }
                HallMason.Sweep(gold, ring, new[] { 0.0, 0, .05, 0, .05, .09, 0, .09 });
            }
            // its two shoulders over the columns: from below and from the end
            foreach (var (inner, outer) in new[] { (r0, r0 - .3), (r1, r1 + .3) })
            {
                V3 h = t * (deep * .5), a = Polar(phi, inner, foot), b = Polar(phi, outer, foot), c = Polar(phi, outer, top);
                stone.Quad(a - h, a + h, b + h, b - h, Down);
                stone.Quad(b - h, b + h, c + h, c - h, b - a);
            }
            var under = new V3[n + 1, 2];
            for (int i = 0; i <= n; i++) { under[i, 0] = Polar(phi, R(i), H(i)) - t * (deep * .5); under[i, 1] = Polar(phi, R(i), H(i)) + t * (deep * .5); }
            var centre = Polar(phi, rm, foot);
            stone.Sheet(under, q => centre - q);
        }

        // A line for an arcade to stand on: a place on it (how far along, how high, how deep behind its face), the ways its
        // face and its length look there, what it carries, and how many metres one step of `at` is.
        sealed class Bearing
        {
            public Func<double, double, double, V3> P;
            public Func<double, V3> O, T;
            public Func<double, double> Under;
            public double Metres = 1;
        }

        // Under a floor's edge (side -1 its inner one, 1 its outer), the face `inset` back from it.
        static Bearing Below(Deck deck, int side, double inset)
        {
            Func<double, double> R = phi => (side < 0 ? deck.Inner(phi) : deck.Outer(phi)) - side * inset;
            return new Bearing
            {
                P = (phi, y, d) => Polar(phi, R(phi) - side * d, y), O = phi => Out(phi) * side, T = On, Under = deck.Under,
                Metres = R((deck.A + deck.B) * .5) * Math.PI / 180,
            };
        }

        // Columns and arches along a line: a column at each of `at`, the arches between them `rise` high under what they
        // carry, sheared along its slope.
        static void Arcade(Part stone, Part gold, Part dark, Bearing line, double[] at, double rise, double deep, double r)
        {
            const double crownStone = .34;   // stone over the arch's crown
            double half = r * 1.33;          // half a block over a column
            const int n = 16;
            var P = line.P;
            Func<double, double> Foot = u => line.Under(u) - crownStone - rise, Top = u => line.Under(u) + .02;
            double w = half / line.Metres;
            for (int i = 0; i < at.Length; i++)
            {
                double u = at[i];
                V3 o = line.O(u), t = line.T(u);
                // the block over the column
                for (int f = 0; f < 2; f++)
                {
                    double d = f == 0 ? 0 : deep;
                    stone.Quad(P(u - w, Foot(u), d), P(u + w, Foot(u), d), P(u + w, Top(u + w), d), P(u - w, Top(u - w), d), o * (f == 0 ? 1 : -1));
                }
                stone.Quad(P(u - w, Foot(u), 0), P(u + w, Foot(u), 0), P(u + w, Foot(u), deep), P(u - w, Foot(u), deep), Down);
                for (int e = -1; e <= 1; e += 2)
                    if (i == 0 && e < 0 || i == at.Length - 1 && e > 0)
                        stone.Quad(P(u + e * w, Foot(u), 0), P(u + e * w, Foot(u), deep), P(u + e * w, Top(u), deep), P(u + e * w, Top(u), 0), t * e);
                // a roundel on its face, and the column
                Roundel(gold, dark, P(u, Foot(u) + (Top(u) - Foot(u)) * .55, 0), o, t, Up, .2);
                Column(stone, gold, P(u, HallFloor, deep * .5), t, V3.Cross(t, Up), Foot(u) - HallFloor, r);
                if (i + 1 == at.Length) continue;

                double a = at[i] + w, b = at[i + 1] - w, mid = (a + b) * .5, hw = (b - a) * .5;
                Func<int, double> F = k => mid - hw * Math.Cos(Math.PI * k / n);
                Func<int, double> H = k => Foot(F(k)) + rise * Math.Sin(Math.PI * k / n);
                double span = hw * line.Metres;
                for (int f = 0; f < 2; f++)
                {
                    double d = f == 0 ? 0 : deep;
                    for (int k = 0; k < n; k++)
                        stone.Quad(P(F(k), H(k), d), P(F(k + 1), H(k + 1), d), P(F(k + 1), Top(F(k + 1)), d), P(F(k), Top(F(k)), d), line.O(mid) * (f == 0 ? 1 : -1));
                }
                var under = new V3[n + 1, 2];
                var ring = new List<Frame>();
                for (int k = 0; k <= n; k++)
                {
                    under[k, 0] = P(F(k), H(k), 0);
                    under[k, 1] = P(F(k), H(k), deep);
                    double g = Math.PI * k / n;
                    V3 away = (line.T(F(k)) * (-Math.Cos(g) / span) + Up * (Math.Sin(g) / rise)).Unit;
                    ring.Add(new Frame(P(F(k), H(k), 0), line.O(F(k)), away));
                }
                var centre = P(mid, Foot(mid), deep * .5);
                stone.Sheet(under, q => centre - q);
                // the archivolt: a stone band with a gold bead, and a keystone with a boss on it
                HallMason.Sweep(stone, ring, new[] { 0.0, 0, .05, 0, .05, .2, .025, .24, 0, .24 });
                HallMason.Sweep(gold, ring, new[] { .05, .055, .075, .055, .075, .1, .05, .1 });
                Keystone(stone, gold, P(mid, Foot(mid) + rise, 0), line.O(mid), line.T(mid), .17, .25, Top(mid) - Foot(mid) - rise - .02);
            }
        }

        // A wedge at an arch's crown, narrower below, `up` high from the crown's edge, a gold boss on it.
        static void Keystone(Part stone, Part gold, V3 crown, V3 o, V3 t, double low, double high, double up)
        {
            var f = new Frame(crown, t, Up);
            HallMason.Plate(stone, f, o, new[] { -low, -.06, low, -.06, high, up, -high, up }, .12, .02);
            HallMason.Ball(gold, crown + o * .12 + Up * (up * .5), .085, 8, 4);
        }

        // ------------------------------------------------------------------ where the hall's walls had holes

        // Seen from the way, the sky stood in the hall in three places: between the two pieces of its round wall on either
        // side (1.7 m wide, floor to cornice), and under the royal balcony, wall to wall.
        static void Openings(Set s)
        {
            var stone = s.New("Hall wall joints", Kind.Stone);
            var gold = s.New("Hall wall joints gilding", Kind.Gold);
            var dark = s.New("Hall wall roundels", Kind.Porphyry);
            var door = s.New("Hall wall doors", Kind.Velvet);
            // the round wall: a recess between the two pilasters with a tall slim column in it, up to the dome's rib
            foreach (double phi in new[] { 9.03, 170.97 })
            {
                V3 o = Out(phi), t = On(phi);
                HallMason.Block(stone, Polar(phi, 32.45, 11.1), t * 1.2, o * .3, Up * 15.15);
                HallMason.Block(stone, Polar(phi, 31.7, 3.05), t * .62, o * .55, Up * .2);
                Column(stone, gold, Polar(phi, 31.72, 3.25), t, o, 19.3, .34);
                HallMason.Pier(stone, Polar(phi, 31.72, 22.5), t, Up, o, .46, .46, new[] { 0.0, 0, .04, .1, .04, .5, .12, .62, .12, 3.7 });
            }
            // under the balcony: an arcade in front, a wall with three doors four metres behind it
            const double front = 121.02, back = 124.3, half = 9.75, top = 8.0;   // 2 cm behind the balcony's own front
            var arcade = new Bearing
            {
                P = (x, y, d) => new V3(x, y, front + d), O = _ => new V3(0, 0, -1), T = _ => new V3(1, 0, 0), Under = _ => top,
            };
            Arcade(stone, gold, dark, arcade, new[] { -9.2, -3.07, 3.07, 9.2 }, 2.3, .8, .45);
            // walls a brick thick, not faces: the sun behind the hall came through and lay across the doors; each a little
            // further up into the balcony than the next, so no two tops lie on one another
            Action<double, double, double, double, double> Wall = (x, z, wide, deep, into) =>
                HallMason.Block(stone, new V3(x, (HallFloor + top + into) * .5, z), new V3(wide * .5, 0, 0), new V3(0, 0, deep * .5), Up * ((top + into - HallFloor) * .5));
            Wall(0, back + .15, 2 * half + .6, .3, .03);
            for (int e = -1; e <= 1; e += 2)
            {
                Wall(e * (half + .15), (front + .1 + back) * .5, .3, back - front - .1, .045);
                Wall(e * 10.15, 121.6, .9, 1, .06);   // up to the round wall
            }
            for (int i = -1; i <= 1; i++) Doors(stone, gold, dark, door, new V3(i * 6.14, HallFloor, back), i == 0 ? 1.9 : 1.55, i == 0 ? 6.4 : 5.6);
            // a cornice over the doors, and a skirting from each door's frame to the next
            Action<double, double, double> Board = (x0, x1, y) =>
                HallMason.Sweep(stone, new[] { new Frame(new V3(x0, y, back), new V3(0, 0, -1), Up), new Frame(new V3(x1, y, back), new V3(0, 0, -1), Up) },
                    new[] { 0.0, -.3, .1, -.3, .1, -.05, .06, .05, .06, .12, 0, .16 });
            Board(-half, half, 7.35);
            foreach (int e in new[] { -1, 1 })
            {
                Board(e * half, e * (6.14 + 1.55 + .3), -3.5);
                Board(e * (6.14 - 1.55 - .3), e * (1.9 + .3), -3.5);
            }
        }

        // A pair of red doors in a stone frame with a round head, gilt panels and rings on them; `foot` the middle of the sill
        // on a wall that looks to -z, the doorway `half` to either side and `high` to the arch's crown.
        static void Doors(Part stone, Part gold, Part dark, Part door, V3 foot, double half, double high)
        {
            V3 o = new V3(0, 0, -1), t = new V3(1, 0, 0);
            const int n = 14;
            double spring = high - half;
            var line = new List<double> { -half, 0, half, 0 };
            for (int i = 0; i <= n; i++) { double a = Math.PI * i / n; line.Add(half * Math.Cos(a)); line.Add(spring + half * Math.Sin(a)); }
            HallMason.Fill(door, new Frame(foot + o * .05, t, Up), line.ToArray(), o);
            var ring = new List<Frame> { new Frame(foot + t * half, o, t), new Frame(foot + t * half + Up * spring, o, t) };
            for (int i = 1; i < n; i++)
            {
                double a = Math.PI * i / n;
                V3 away = t * Math.Cos(a) + Up * Math.Sin(a);
                ring.Add(new Frame(foot + Up * spring + away * half, o, away));
            }
            ring.Add(new Frame(foot - t * half + Up * spring, o, t * -1));
            ring.Add(new Frame(foot - t * half, o, t * -1));
            HallMason.Sweep(stone, ring, new[] { 0.0, -.02, .2, -.02, .24, .04, .24, .2, .18, .26, .18, .4, .1, .46, 0, .46 });
            HallMason.Sweep(gold, ring, new[] { .24, .08, .27, .1, .27, .15, .24, .17 });
            var f = new Frame(foot + o * .05, t, Up);
            // the leaves' meeting, a transom under the round head, two gilt frames and a ring on each leaf
            Border(gold, f, o, -.045, .045, .02, spring, .045, .05);
            Border(gold, f, o, -half, half, spring - .05, spring + .05, .05, .06);
            for (int e = -1; e <= 1; e += 2)
            {
                double a = e < 0 ? -half + .16 : .14, b = e < 0 ? -.14 : half - .16;
                Border(gold, f, o, a, b, .22, spring * .36, .05, .035);
                Border(gold, f, o, a, b, spring * .36 + .16, spring - .2, .05, .035);
                HallMason.Ring(gold, foot + o * .12 + t * (e * .3) + Up * 1.55, t, o, Up, .12, .022, 14, 5);
            }
            Roundel(gold, dark, foot + Up * (spring + half * .42) + o * .05, o, t, Up, half * .24);
            Keystone(stone, gold, foot + Up * high + o * .2, o, t, .16, .24, .55);
        }

        // ------------------------------------------------------------------ the hall's order

        // A column `height` high from its foot: a moulded base, a shaft that swells a little, a gilt ring and a capital of
        // gilt leaves under a square slab. x and z are its faces' ways.
        static void Column(Part stone, Part gold, V3 foot, V3 x, V3 z, double height, double r)
        {
            double plinth = r * .55, cap = r * 2.5, neck = height - cap;
            HallMason.Pier(stone, foot, x, Up, z, r * 1.5, r * 1.5, new[] { 0.0, 0, 0, plinth - .03, -.03, plinth });
            HallMason.Lathe(stone, foot, x, Up, z, HallMason.Join(
                HallMason.Arc(r * 1.25, plinth + r * .16, r * .18, r * .16, -90, 90, 4),
                new[] { r * 1.18, plinth + r * .36, r * 1.12, plinth + r * .5 },
                HallMason.Arc(r * 1.1, plinth + r * .64, r * .13, r * .12, -90, 90, 4),
                new[] { r * 1.06, plinth + r * .8, r, plinth + r * 1.05, r * 1.0, height * .34, r * .955, height * .68, r * .87, neck - r * .12, r * .92, neck }), 14);
            HallMason.Ring(gold, foot + Up * (plinth + r * .43), x, Up, z, r * 1.13, r * .055, 14, 4);
            Capital(stone, gold, foot + Up * neck, x, z, cap, r);
        }

        // The hall's capital on a shaft r thick, `cap` high: a gilt ring, a bell with two rings of leaves, a square slab.
        static void Capital(Part stone, Part gold, V3 neck, V3 x, V3 z, double cap, double r)
        {
            HallMason.Ring(gold, neck, x, Up, z, r * .92, r * .1, 14, 5);
            HallMason.Lathe(stone, neck, x, Up, z, new[] { r * .86, 0, r * .88, cap * .45, r * 1.0, cap * .68, r * 1.2, cap * .82, r * 1.28, cap * .84 }, 14);
            for (int k = 0; k < 16; k++)
            {
                double a = Math.PI * k / 8, high = cap * (k % 2 == 0 ? .46 : .74), wide = r * (k % 2 == 0 ? .25 : .17);
                V3 o = x * Math.Cos(a) + z * Math.Sin(a), t = x * -Math.Sin(a) + z * Math.Cos(a);
                Leaf(gold, neck + Up * (r * .06) + o * (r * .9), o, t, high, wide, r * .42);
            }
            HallMason.Pier(stone, neck + Up * (cap * .83), x, Up, z, r * 1.12, r * 1.12, new[] { 0.0, 0, .06, cap * .05, .06, cap * .1, .1, cap * .12, .1, cap * .17 });
            HallMason.Slab4(stone, neck + Up * (cap * .83), x * (r * 1.12), z * (r * 1.12), Down);   // its corners stand out over the round bell
        }

        // ------------------------------------------------------------------ the floating stones' columns

        // Each of the eight stones is the top of a column of its own (they hung in the air): the column goes up and down with
        // its stone through a collar on the hall's floor. In the stone's frame: its top's middle the origin, x along the way,
        // z out from the hub; long enough for the highest at the top of its rise.
        public const double StoneThick = .5, StoneShaft = .36, StoneColumn = 17;
        public static readonly double[] StoneAngles = { 376.25, 384.75, 393.25, 401.75, 410.25, 418.75, 427.25, 435.75 };

        public static List<Part> StoneColumnParts()
        {
            var s = new Set();
            var stone = s.New("Pad column", Kind.Stone);
            var gold = s.New("Pad column gilding", Kind.Gold);
            const double r = StoneShaft, cap = r * 2.5, desk = .62;
            V3 x = HallMason.X, z = HallMason.Z;
            // the desk under the stone: narrower than the stone, so the easy way's small stones still come up between two
            double y = -StoneThick + .03;
            HallMason.Pier(stone, Up * (y - desk), x, Up, z, .44, .44, HallMason.Join(
                new[] { 0.0, 0, .05, 0, .05, .06 }, HallMason.Arc(.62, .06, .5, .4, 180, 90, 6), new[] { .66, .46, .66, .56, .69, .58, .69, .62 }));
            HallMason.Pier(gold, Up * (y - .13), x, Up, z, 1.1, 1.1, new[] { 0.0, 0, .025, .012, .025, .042, 0, .054 }, 38, false);
            Capital(stone, gold, Up * (y - desk - cap), x, z, cap, r);
            double neck = y - desk - cap, foot = -StoneColumn;
            HallMason.Lathe(stone, Up * foot, x, Up, z, new[] { r, 0, r, (neck - foot) * .5, r * .92, neck - foot }, 16);
            // gilt bands down the shaft: they show it moving
            for (double at = neck - 1.9; at > foot + .5; at -= 2.4)
                HallMason.Lathe(gold, Up * at, x, Up, z, new[] { r * .95, -.09, r * 1.06, -.07, r * 1.1, -.03, r * 1.1, .03, r * 1.06, .07, r * .95, .09 }, 16, 50);
            return s.Parts;
        }

        static void StoneCollars(Set s)
        {
            var stone = s.New("Pad column collars", Kind.Stone);
            var gold = s.New("Pad column collars gilding", Kind.Gold);
            const double r = StoneShaft;
            foreach (double phi in StoneAngles)
            {
                V3 foot = Polar(phi, StairHallEasyRules.SpiralRadius(phi), HallFloor), x = On(phi), z = Out(phi);
                HallMason.Pier(stone, foot, x, Up, z, .82, .82, new[] { 0.0, 0, 0, .16, -.03, .19 });
                HallMason.Pier(stone, foot + Up * .19, x, Up, z, .68, .68, new[] { 0.0, 0, 0, .2, -.03, .23 });
                HallMason.Lathe(stone, foot + Up * .4, x, Up, z, HallMason.Join(
                    HallMason.Arc(r + .17, .1, .1, .1, -90, 90, 4), new[] { r + .15, .22, r + .1, .3, r + .1, .5 }, HallMason.Arc(r + .06, .56, .07, .06, -60, 90, 4), new[] { r - .02, .62 }), 16);
                HallMason.Ring(gold, foot + Up * .64, x, Up, z, r + .13, .03, 16, 4);
                HallMason.Ring(gold, foot + Up * 1.02, x, Up, z, r + .05, .035, 16, 4);
            }
        }

        // An acanthus leaf standing against a bell: up `high`, curling `curl` out at its tip.
        static void Leaf(Part p, V3 at, V3 o, V3 t, double high, double wide, double curl)
        {
            const int n = 5;
            var g = new V3[n + 1, 3];
            for (int i = 0; i <= n; i++)
            {
                double k = i / (double)n, w = wide * (i == n ? .12 : .75 + .5 * Math.Sin(Math.PI * k));
                double y = high * (k < .8 ? k / .8 : 1 - (k - .8) * .55), d = curl * (k < .55 ? .08 * k : .044 + Math.Pow((k - .55) / .45, 1.6));
                g[i, 0] = at + Up * y + o * (d - .02) - t * w;
                g[i, 1] = at + Up * (y + (i == n ? 0 : .01)) + o * (d + .035);
                g[i, 2] = at + Up * y + o * (d - .02) + t * w;
            }
            p.Sheet(g, _ => o);
        }

        // ------------------------------------------------------------------ the dive landings' fans

        static void DiveFans(Set s)
        {
            var stone = s.New("Hall fans", Kind.Stone);
            var gold = s.New("Hall fans gilding", Kind.Gold);
            foreach (var d in Dives)
            {
                int fans = d.B - d.A > 18 ? 2 : 1;
                for (int i = 0; i < fans; i++) Fan(stone, gold, d, d.A + (d.B - d.A) * i / fans, d.A + (d.B - d.A) * (i + 1) / fans);
            }
        }

        // A tall fluted column that opens like a palm under a floor from angle a to b.
        static void Fan(Part stone, Part gold, Deck deck, double a, double b)
        {
            const double r = .4, high = 3.1, frame = .14;
            const int around = 32, up = 9;
            double phi = (a + b) * .5, rad = StairHallEasyRules.SpiralRadius(phi), top = deck.Under(phi) - frame, neck = top - high;
            double ha = (b - a) * .5 * Math.PI / 180 * rad - .12, hb = (deck.Outer(phi) - deck.Inner(phi)) * .5 - .1, rm = (deck.Outer(phi) + deck.Inner(phi)) * .5;
            var foot = Polar(phi, rm, HallFloor);
            Column2(stone, gold, foot, On(phi), Out(phi), neck - HallFloor, r);
            Func<double, double> Edge = f => 1 / Math.Pow(Math.Pow(Math.Abs(Math.Cos(f)) / ha, 7) + Math.Pow(Math.Abs(Math.Sin(f)) / hb, 7), 1 / 7.0);
            Func<double, double, V3> P = (f, g) =>
            {
                // f round the fan, g 0 (its neck, upright) .. 90 (under the floor, level)
                double k = 1 - Math.Cos(g * Math.PI / 180), q = r + (Edge(f) - r) * k, t = q * Math.Cos(f), o = q * Math.Sin(f);
                double at = phi + t / rad * 180 / Math.PI;
                return Polar(at, StairHallEasyRules.SpiralRadius(at) + (rm - rad) + o, neck + high * Math.Sin(g * Math.PI / 180));
            };
            var skin = new V3[around + 1, up + 1];
            for (int i = 0; i <= around; i++)
                for (int j = 0; j <= up; j++) skin[i, j] = P(2 * Math.PI * (i % around) / around, 90.0 * j / up);
            var axis = foot;
            stone.Sheet(skin, q => new V3(q.X - axis.X, -2.2, q.Z - axis.Z));
            // the frame it ends in under the floor
            var edge = new List<Frame>();
            for (int i = 0; i < around; i++)
            {
                double f = 2 * Math.PI * i / around;
                V3 c = P(f, 90), t = (P(f + .01, 90) - P(f - .01, 90)).Unit, n = V3.Cross(Up, t);
                if (V3.Dot(n, c - axis) < 0) n = n * -1;
                edge.Add(new Frame(c, n, Up));
            }
            HallMason.Sweep(stone, edge, new[] { -.12, 0, .0, 0, .05, .03, .05, .09, .02, .16 }, true);
            HallMason.Sweep(gold, edge, new[] { .05, .035, .07, .045, .07, .075, .05, .085 }, true, 70);
            // sixteen ribs, every second one gilt, and two rings across them
            for (int i = 0; i < 16; i++)
            {
                double f = Math.PI * i / 8 + Math.PI / 16;
                var way = new List<Frame>();
                for (int j = 0; j <= up; j++)
                {
                    double g = 88.0 * j / up;
                    V3 c = P(f, g), e = P(f, g + 1) - P(f, g - 1), side = P(f + .03, g) - P(f - .03, g), n = V3.Cross(e, side).Unit;
                    if (V3.Dot(n, new V3(c.X - axis.X, -2.2, c.Z - axis.Z)) < 0) n = n * -1;
                    way.Add(new Frame(c, n, V3.Cross(e.Unit, n)));
                }
                HallMason.Sweep(i % 2 == 0 ? gold : stone, way, new[] { -.02, -.05, .05, -.035, .05, .035, -.02, .05 }, false, 38, true);
            }
            foreach (double g in new[] { 38.0, 66 })
            {
                var ring = new List<Frame>();
                for (int i = 0; i < around; i++)
                {
                    double f = 2 * Math.PI * i / around;
                    V3 c = P(f, g), e = P(f, g + 1) - P(f, g - 1), side = P(f + .03, g) - P(f - .03, g), n = V3.Cross(e, side).Unit;
                    if (V3.Dot(n, new V3(c.X - axis.X, -2.2, c.Z - axis.Z)) < 0) n = n * -1;
                    ring.Add(new Frame(c, n, e.Unit));
                }
                HallMason.Sweep(stone, ring, new[] { -.02, -.06, .06, -.04, .06, .04, -.02, .06 }, true);
            }
        }

        // The fans' shaft: the hall's base, a fluted shaft, a broad gilt ring where the palm opens.
        static void Column2(Part stone, Part gold, V3 foot, V3 x, V3 z, double height, double r)
        {
            double plinth = r * .7;
            HallMason.Pier(stone, foot, x, Up, z, r * 1.6, r * 1.6, new[] { 0.0, 0, 0, plinth - .03, -.03, plinth });
            HallMason.Lathe(stone, foot, x, Up, z, HallMason.Join(
                HallMason.Arc(r * 1.32, plinth + r * .17, r * .2, r * .17, -90, 90, 4),
                new[] { r * 1.2, plinth + r * .4 },
                HallMason.Arc(r * 1.14, plinth + r * .62, r * .14, r * .13, -90, 90, 4),
                new[] { r * 1.1, plinth + r * .8, r * 1.02, plinth + r * 1.05 }), 14);
            // flutes: a scalloped section run up the axis
            const int n = 12;
            var line = new double[(n * 3 + 1) * 2];
            for (int i = 0; i <= n * 3; i++)
            {
                double a = -2 * Math.PI * i / (n * 3), q = i % 3 == 0 ? r : r * .9;
                line[i * 2] = q * Math.Cos(-a);
                line[i * 2 + 1] = q * Math.Sin(-a);
            }
            line[n * 6] = line[0]; line[n * 6 + 1] = line[1];
            var way = new[] { new Frame(foot + Up * (plinth + r * .95), x, z), new Frame(foot + Up * height, x, z) };
            HallMason.Sweep(stone, way, line, false, 30);
            HallMason.Lathe(gold, foot + Up * (height - r * .5), x, Up, z, HallMason.Join(
                new[] { r * .95, 0 }, HallMason.Arc(r * 1.05, r * .14, r * .12, r * .12, -90, 90, 4), new[] { r * 1.02, r * .3 },
                HallMason.Arc(r * 1.12, r * .46, r * .16, r * .14, -90, 90, 4), new[] { r * .95, r * .64 }), 14);
        }

        // ------------------------------------------------------------------ the drum's ribs

        // Where the ribs spring from: a belt round the dais's drum, plain between them (the drum itself keeps no columns:
        // "원형 기둥에 기둥으로 된 것들 지워", R410 and R823).
        public const double BeltY = 5.4;
        public static readonly double[] RibAngles = { 581, 594, 607.5, 621, 633.5, 645, 656, 667, 678, 689, 700, 710.5 };

        static void DrumRibs(Set s)
        {
            var stone = s.New("Hall drum ribs", Kind.Stone);
            var gold = s.New("Hall drum gilding", Kind.Gold);
            // the belt
            HallMason.Lathe(stone, new V3(0, BeltY - .62, StairHallEasyRules.HubZ), new[]
                { 7.98, 0, 8.1, .1, 8.1, .2, 8.24, .3, 8.24, .52, 8.34, .56, 8.34, .66, 8.2, .74, 7.98, .78 }, 72);
            HallMason.Ring(gold, new V3(0, BeltY - .47, StairHallEasyRules.HubZ), HallMason.X, Up, HallMason.Z, 8.12, .045, 72, 5);
            HallMason.Ring(gold, new V3(0, BeltY - .01, StairHallEasyRules.HubZ), HallMason.X, Up, HallMason.Z, 8.36, .03, 72, 4);
            foreach (double phi in RibAngles)
            {
                var deck = phi < 640 ? Windy : Last;
                double reach = deck.Outer(phi) - .22 - DrumRadius, top = deck.Under(phi) + .02, high = top - .28 - BeltY;
                Rib(stone, gold, phi, reach, high, deck.Inner(phi) - DrumRadius, top);
            }
            // and one under the doorstep's free corner
            Rib(stone, gold, 723, 1.95, DaisTop - StepThick - .26 - BeltY, .02, DaisTop - StepThick + .02);
        }

        // One rib: up out of the belt and over, level under the floor's outer edge; between it and the floor a web with a
        // gilt ring in it.
        static void Rib(Part stone, Part gold, double phi, double reach, double high, double inner, double top)
        {
            const int n = 18;
            V3 o = Out(phi), t = On(phi), foot = Polar(phi, DrumRadius, BeltY);
            var way = new List<Frame>();
            for (int i = 0; i <= n; i++)
            {
                double a = 90.0 * i / n * Math.PI / 180, c = Math.Cos(a), d = Math.Sin(a);
                V3 at = foot + o * (reach * (1 - c)) + Up * (high * d);
                // square to the curve, on its hollow side (down and out)
                V3 along = (o * (reach * d) + Up * (high * c)).Unit;
                way.Add(new Frame(at, V3.Cross(along, t) * (V3.Dot(V3.Cross(along, t), o + Down) < 0 ? -1 : 1), t));
            }
            const double w = .19, h = .26;   // half its width, its depth back from the curve
            HallMason.Sweep(stone, way, new[] { -h, -w, 0, -w, .05, -w + .06, .05, w - .06, 0, w, -h, w, -h, -w }, false, 38, true);
            HallMason.Sweep(gold, way, HallMason.Arc(.05, 0, .05, .05, -90, 90, 4));
            // the web under the floor, from the inner edge out to where the rib meets it
            const int m = 8;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < m; i++)
                {
                    Func<int, double> R = k => inner + .12 + (reach - inner - .2) * k / m;
                    Func<double, double> H = q => high * Math.Sqrt(Math.Max(0, 1 - (1 - q / reach) * (1 - q / reach))) + .1;
                    V3 a = foot + o * R(i) + Up * H(R(i)), b = foot + o * R(i + 1) + Up * H(R(i + 1));
                    V3 c = foot + o * R(i + 1), d = foot + o * R(i);
                    c.Y = top; d.Y = top;
                    stone.Quad(a + t * (side * .1), b + t * (side * .1), c + t * (side * .1), d + t * (side * .1), t * side);
                }
            {
                double q = inner + .12;
                V3 a = foot + o * q + Up * (high * Math.Sqrt(Math.Max(0, 1 - (1 - q / reach) * (1 - q / reach))) + .1), b = foot + o * q;
                b.Y = top;
                stone.Quad(a - t * .1, a + t * .1, b + t * .1, b - t * .1, o * -1);
            }
            // a console under the foot, and a gilt pendant
            HallMason.Pier(stone, foot + o * .12 - Up * 1.35, t, Up, o, .1, .02, new[] { -.02, 0, .06, .14, .08, .3, .16, .52, .18, .62, .18, .74 });
            HallMason.Ball(gold, foot + o * .16 - Up * 1.4, .09, 8, 5);
        }

        // ------------------------------------------------------------------ frames and lanterns

        // A flat gold frame on a face, x0..x1 by y0..y1 in f, `w` broad, `d` proud of it.
        static void Border(Part gold, HallMason.Frame f, V3 n, double x0, double x1, double y0, double y1, double w, double d)
        {
            Action<double, double, double, double> Bar = (a, b, c, e) =>
            {
                HallMason.Slab4(gold, f[(a + b) * .5, (c + e) * .5] + n * d, f.U * ((b - a) * .5), f.V * ((e - c) * .5), n);
            };
            Bar(x0, x1, y0, y0 + w); Bar(x0, x1, y1 - w, y1); Bar(x0, x0 + w, y0 + w, y1 - w); Bar(x1 - w, x1, y0 + w, y1 - w);
            // the frame's outer and inner edges, seen from the side
            Action<double, double, double, double, V3> Rim = (a, c, b, e, m) =>
                gold.Quad(f[a, c], f[b, e], f[b, e] + n * d, f[a, c] + n * d, m);
            Rim(x0, y0, x1, y0, Down); Rim(x0, y1, x1, y1, Up); Rim(x0, y0, x0, y1, f.U * -1); Rim(x1, y0, x1, y1, f.U);
            x0 += w; x1 -= w; y0 += w; y1 -= w;
            if (x1 - x0 < .01 || y1 - y0 < .01) return;   // two bars side by side
            Rim(x0, y0, x1, y0, Up); Rim(x0, y1, x1, y1, Down); Rim(x0, y0, x0, y1, f.U); Rim(x1, y0, x1, y1, f.U * -1);
        }

        // The grand stair's crown lantern: a gilt cup, a glowing globe in a cage of gilt bands, a crown.
        static void CrownLantern(Part gold, Part globe, V3 foot, V3 t, V3 o, double k, bool near)
        {
            int n = near ? 16 : 8;
            HallMason.Lathe(gold, foot, t, Up, o, near
                ? new[] { .1 * k, 0, .1 * k, .03 * k, .06 * k, .05 * k, .045 * k, .09 * k, .05 * k, .12 * k, .09 * k, .16 * k, .125 * k, .19 * k, .13 * k, .215 * k, .11 * k, .225 * k }
                : new[] { .1 * k, 0, .045 * k, .09 * k, .13 * k, .2 * k, .1 * k, .225 * k }, n, 50);
            V3 c = foot + Up * (.36 * k);
            HallMason.Lathe(globe, c, t, Up, o, HallMason.Arc(0, 0, .155 * k, .155 * k, -70, 75, near ? 8 : 5), n, 80);
            if (near)
                for (int i = 0; i < 3; i++)
                {
                    double a = Math.PI * i / 3;
                    V3 u = t * Math.Cos(a) + o * Math.Sin(a);
                    HallMason.Ring(gold, c, u, V3.Cross(u, Up), Up, .16 * k, .009 * k, 24, 4);
                }
            V3 crown = foot + Up * (.5 * k);
            HallMason.Lathe(gold, crown, t, Up, o, new[] { .085 * k, 0, .098 * k, .005 * k, .104 * k, .045 * k, .095 * k, .05 * k }, n, 50);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                V3 e = t * Math.Cos(a) + o * Math.Sin(a), s = V3.Cross(Up, e), b = crown + Up * (.045 * k) + e * (.1 * k), tip = b + Up * (.075 * k) + e * (.022 * k);
                gold.Quad(b - s * (.045 * k), b + s * (.045 * k), tip, b - s * (.045 * k), e);
                gold.Quad(b - s * (.045 * k), b + s * (.045 * k), tip, b - s * (.045 * k), e * -1);
                if (near) HallMason.Ball(gold, tip, .014 * k, 6, 4);
            }
            HallMason.Lathe(gold, crown + Up * (.04 * k), t, Up, o, HallMason.Arc(0, 0, .088 * k, .1 * k, 0, 90, near ? 5 : 3), n, 80);
            HallMason.Ball(gold, crown + Up * (.155 * k), .022 * k, near ? 8 : 5, near ? 5 : 3);
        }
    }
}

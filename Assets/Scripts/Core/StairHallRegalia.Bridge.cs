using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The glass stones as the hall's own (R1191; the user, 12-25: "오징어게임 다리도 반드시 기획적으로 필요한 구간인데, '대계단
    // 현관홀' 컨셉에 맞춰야 해. 단순히 유리 판자만 덩그러니 있기 보다 ... '대계단 현관홀'에 있을 법한 무언가로"): a chandelier laid
    // out as a bridge. Two gilt chains swing from lamp standards on the dais to two on the balcony; from them hang seven
    // trays, each two crystal panes in gilt frames tied into one, with candles along their outer sides, crystal drops
    // under them and strings of beads from tray to tray.
    //
    // The squares stay GuessBridge's: which of a pair holds, how it breaks, its collider. Nothing here has one, everything
    // is the same either side, and a frame whose pane has gone stands empty until it is back.
    public static partial class StairHallRegalia
    {
        // GrandStairHallBuilder's squares (keep in step): seven rows of two, 1.8 m, their tops at DaisTop, .3 m thick.
        public const int BridgeRows = 7;
        public const double PaneSize = 1.8, PaneInner = .6, PaneThick = .3, RowFrom = 101.05, RowStep = 2.85;
        public static double RowMiddle(int row) => RowFrom + PaneSize * .5 + row * RowStep;

        // The chains' ends (the masts' tops) and how low they hang (their middle 2.5 m over the glass: seen from the side they
        // pass over a pawn's head, not through it); the masts stand just outside the dais's edge and the balcony's front.
        public const double MastAngle = 66, DaisEdge = 8, BalconyFront = 121, BalconyMast = 3.4, ChainTop = 20.9, ChainSag = 2.4, MastHalf = .2, MastOut = .21;
        const double Rim = .09;   // a frame's width round its pane

        static V3 DaisMast(int side) => Polar(side > 0 ? MastAngle : 180 - MastAngle, DaisEdge + MastOut, DaisTop);
        static V3 BalconyMastFoot(int side) => new V3(side * BalconyMast, DaisTop, BalconyFront - MastOut);

        // A chain at t (0 the dais, 1 the balcony).
        static V3 ChainAt(int side, double t)
        {
            V3 a = DaisMast(side), b = BalconyMastFoot(side);
            a.Y = b.Y = ChainTop;
            return a + (b - a) * t + Down * (4 * ChainSag * t * (1 - t));
        }

        static double ChainOver(int side, double z)
        {
            double a = DaisMast(side).Z;
            return (z - a) / (BalconyFront - MastOut - a);
        }

        // What hangs over and under the panes: chains, rods, candle arms (its name is asked for by Course01v4Builder). "fx" in
        // the slight parts' names: the course's eagle takes them for no wall (CourseEagleWalls) and comes for a pawn between
        // the chains; the frames and the standards it keeps clear of.
        public const string BridgeChains = "Crystal bridge chains fx";

        public static List<Part> Bridge()
        {
            var s = new Set();
            var stone = s.New("Crystal bridge bases", Kind.Stone);
            var gold = s.New("Crystal bridge gilding", Kind.Gold);
            var fine = s.New(BridgeChains, Kind.Gold);
            var crystal = s.New("Crystal bridge drops fx", Kind.Lustre);
            var wax = s.New("Crystal bridge candles fx", Kind.Wax);
            var flame = s.New("Crystal bridge flames fx", Kind.Flame);
            var globe = s.New("Crystal bridge lanterns", Kind.Globe);
            for (int row = 0; row < BridgeRows; row++) Tray(gold, fine, crystal, wax, flame, RowMiddle(row));
            for (int side = -1; side <= 1; side += 2)
            {
                Chain(fine, side);
                Mast(stone, gold, globe, crystal, DaisMast(side), Polar(side > 0 ? MastAngle : 180 - MastAngle, 1, 0) - Polar(0, 0, 0));
                Mast(stone, gold, globe, crystal, BalconyMastFoot(side), new V3(0, 0, -1));
                // beads from joint to joint under the chain
                V3 from = ChainAt(side, 0);
                for (int row = 0; row <= BridgeRows; row++)
                {
                    V3 to = row < BridgeRows ? ChainAt(side, ChainOver(side, RowMiddle(row))) : ChainAt(side, 1);
                    Beads(crystal, from, to, .34, .04, .3);
                    from = to;
                }
            }
            // beads from tray to tray, and to the dais and the balcony
            foreach (double x in new[] { -2.2, -.8, .8, 2.2 })
                for (int row = 0; row <= BridgeRows; row++)
                {
                    double z0 = row == 0 ? StairHallEasyRules.HubZ + Math.Sqrt(8.28 * 8.28 - x * x) : RowMiddle(row - 1) + PaneSize * .5 + Rim;
                    double z1 = row == BridgeRows ? 120.86 : RowMiddle(row) - PaneSize * .5 - Rim;
                    Beads(crystal, new V3(x, DaisTop - .2, z0), new V3(x, DaisTop - .2, z1), .2, .034, .13);
                }
            return s.Parts;
        }

        // One row: its two frames, what ties them, what they hang by, their candles and drops.
        static void Tray(Part gold, Part fine, Part crystal, Part wax, Part flame, double z)
        {
            const double half = PaneSize * .5, middle = PaneInner + half, y = DaisTop;
            V3 e = new V3(1, 0, 0), n = new V3(0, 0, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                // the frame: a moulding round the pane, its top a hair under the pane's (its inner sides: EmptyFrame)
                var c = new V3(side * middle, y, z);
                HallMason.Sweep(gold, Rectangle(c.X - half, c.X + half, z - half, z + half, y), new[]
                {
                    -.012, -.345, .03, -.36, .062, -.345, .07, -.31, .05, -.275, .035, -.265, .035, -.125, .05, -.115, .078, -.09, Rim, -.06, Rim, -.04, .07, -.02, .035, -.014, .004, -.018,
                }, true);
                // its corners: a gilt block with a boss, a drop under it; all of it under the glass, which the easy way spreads over it
                for (int i = 0; i < 4; i++)
                {
                    V3 u = e * (i % 2 == 0 ? 1 : -1), v = n * (i < 2 ? 1 : -1), at = c + (u + v) * (half + Rim * .5);
                    HallMason.Pier(gold, at + Down * .37, e, Up, n, .052, .052, new[] { .0, 0, .012, .015, .012, .336, .0, .35 });
                    HallMason.Ball(gold, at + Down * .052, .042, 8, 4);
                    Drop(crystal, at + Down * .38, 1.0);
                }
                for (int i = -1; i <= 1; i++)
                    foreach (int k in new[] { -1, 1 })
                    {
                        if (i == 0) Drop(crystal, c + e * (k * (half + .04)) + Down * .36, .8);
                        Drop(crystal, c + e * (i * half * .5) + n * (k * (half + .04)) + Down * .36, i == 0 ? 1.0 : .7);
                    }

                // hung from the chain over it by two rods that meet in a gilt knot
                V3 joint = ChainAt(side, ChainOver(side, z));
                foreach (int k in new[] { -1, 1 })
                {
                    V3 foot = c + e * (side * (half + Rim * .5)) + n * (k * (half + Rim * .5)) + Up * .03;
                    HallMason.Tube(fine, new[] { foot, joint }, .016, 6);
                    HallMason.Ball(fine, foot + (joint - foot) * .5, .032, 6, 4);
                    HallMason.Ball(fine, foot + (joint - foot) * .06, .028, 6, 4);
                }
                Knot(fine, crystal, wax, flame, joint, side);

                // two candle arms on the outer side, as the hall's chandeliers have them
                foreach (int k in new[] { -1, 1 })
                {
                    V3 a = c + e * (side * (half + .05)) + n * (k * .42) + Down * .2;
                    var arm = new List<V3>();
                    for (int i = 0; i <= 8; i++)
                    {
                        double t = i / 8.0;
                        arm.Add(a + e * (side * .34 * t) + Up * (-.16 * Math.Sin(Math.PI * Math.Min(1, t * 1.35)) + .13 * t * t));
                    }
                    HallMason.Tube(fine, arm, .019, 6);
                    Candle(fine, crystal, wax, flame, arm[8], .055, .19);
                }
            }
            // the two frames made one: rods across with a gilt ring and a long drop between them
            foreach (int k in new[] { -1, 1 })
            {
                V3 a = new V3(-PaneInner + Rim * .4, y - .2, z + k * .56), b = new V3(PaneInner - Rim * .4, y - .2, z + k * .56);
                HallMason.Tube(gold, HallMason.Hanging(a, b, .05, 6), .02, 6);
                foreach (double t in new[] { .25, .5, .75 }) HallMason.Ball(gold, a + (b - a) * t + Down * (.2 * t * (1 - t)), .04, 8, 4);
            }
            for (int k = 0; k < 4; k++)
            {
                double f = Math.PI * (.25 + .5 * k);
                V3 out1 = e * (Math.Cos(f) * .19) + n * (Math.Sin(f) * .19), corner = new V3(Math.Sign(Math.Cos(f)) * (PaneInner - Rim * .4), y - .2, z + Math.Sign(Math.Sin(f)) * .56);
                HallMason.Tube(gold, new[] { new V3(0, y - .24, z) + out1, corner }, .014, 5);
            }
            HallMason.Ring(gold, new V3(0, y - .24, z), e, Up, n, .2, .024, 18, 6);
            HallMason.Ball(gold, new V3(0, y - .24, z), .07, 10, 6);
            HallMason.Tube(gold, new[] { new V3(-.2, y - .24, z), new V3(.2, y - .24, z) }, .012, 5);
            HallMason.Tube(gold, new[] { new V3(0, y - .24, z - .2), new V3(0, y - .24, z + .2) }, .012, 5);
            Drop(crystal, new V3(0, y - .3, z), 1.7);
        }

        // Three cut stones under each other, the last a long one.
        static void Drop(Part crystal, V3 top, double k)
        {
            HallMason.Gem(crystal, top + Down * (.035 * k), Up, .026 * k, .035 * k, .035 * k, 5);
            HallMason.Gem(crystal, top + Down * (.11 * k), Up, .036 * k, .042 * k, .042 * k, 5);
            HallMason.Gem(crystal, top + Down * (.215 * k), Up, .05 * k, .065 * k, .15 * k, 6);
        }

        // A string of cut beads, one every `pitch`, the middle ones bigger.
        static void Beads(Part crystal, V3 a, V3 b, double sag, double r, double pitch)
        {
            double length = (b - a).Length;
            int n = Math.Max(3, (int)Math.Round(length / pitch));
            var way = HallMason.Hanging(a, b, sag, n);
            for (int i = 1; i < n; i++)
            {
                double k = i % 3 == 0 ? 1.45 : 1, q = r * k;
                HallMason.Gem(crystal, way[i], Up, q, q * 1.1, q * (i % 3 == 0 ? 1.9 : 1.1), 5);
            }
        }

        // A cup on a gilt foot, a candle in it and its flame, a drop below.
        static void Candle(Part gold, Part crystal, Part wax, Part flame, V3 at, double r, double high)
        {
            HallMason.Lathe(gold, at + Down * .035, new[] { 0, -.02, .022, -.01, .03, .01, .02, .03, .025, .04, r * 1.5, .055, r * 1.65, .068, r * 1.4, .075, r * .8, .08 }, 10, 50);
            HallMason.Lathe(wax, at + Up * .04, new[] { r * .62, 0, r * .6, high * .93, r * .45, high, 0, high * .97 }, 8, 50);
            HallMason.Lathe(flame, at + Up * (.045 + high), new[] { .004, 0, r * .42, .035, r * .5, .06, r * .32, .1, 0, .165 }, 7, 80);
            HallMason.Gem(crystal, at + Down * .13, Up, .03, .05, .09, 5);
        }

        // Where a tray's rods meet on the chain: a gilt knot with leaves, a candle on it, a long drop under it.
        static void Knot(Part gold, Part crystal, Part wax, Part flame, V3 at, int side)
        {
            HallMason.Lathe(gold, at + Down * .12, new[] { 0, -.03, .035, -.01, .05, .03, .1, .08, .115, .12, .1, .16, .05, .2, .035, .24, .06, .27, .03, .3 }, 12, 50);
            for (int i = 0; i < 6; i++)
            {
                double a = Math.PI * i / 3;
                V3 o = HallMason.X * Math.Cos(a) + HallMason.Z * Math.Sin(a);
                Leaf(gold, at + Down * .02 + o * .07, o, V3.Cross(Up, o), .16, .04, .11);
            }
            Candle(gold, crystal, wax, flame, at + Up * .2, .06, .22);
            Drop(crystal, at + Down * .15, 1.5);
        }

        // The chain itself: oval links, every second one turned.
        static void Chain(Part gold, int side)
        {
            const double pitch = .175;
            V3 last = ChainAt(side, 0);
            double length = 0;
            const int steps = 400;
            for (int i = 1; i <= steps; i++) { V3 p = ChainAt(side, i / (double)steps); length += (p - last).Length; last = p; }
            int links = (int)Math.Round(length / pitch);
            double walked = 0, next = pitch * .5;
            int k = 0;
            last = ChainAt(side, 0);
            for (int i = 1; i <= steps && k < links; i++)
            {
                V3 p = ChainAt(side, i / (double)steps);
                double d = (p - last).Length;
                while (k < links && walked + d >= next)
                {
                    V3 at = last + (p - last) * ((next - walked) / d), t = (p - last).Unit, x = V3.Cross(Up, t).Unit, y = V3.Cross(t, x);
                    V3 across = k % 2 == 0 ? x : y, axis = k % 2 == 0 ? y : x;
                    HallMason.Ring(gold, at, t * 1.55, axis, across, .062, .02, 10, 4);
                    k++;
                    next += pitch;
                }
                walked += d;
                last = p;
            }
        }

        // A lamp standard: a stone newel on a bracket under the cornice, gold frames on its faces as the grand stair's have, on it
        // a turned gilt shaft, the hook its chain hangs from, a crown lantern.
        static void Mast(Part stone, Part gold, Part globe, Part crystal, V3 foot, V3 o)
        {
            const double h = MastHalf;
            V3 t = V3.Cross(Up, o);
            HallMason.Pier(stone, foot, t, Up, o, h, h, new[]
                { -.13, -.66, -.1, -.6, -.08, -.5, -.02, -.38, .013, -.3, .013, -.12, .03, -.1, .03, .1, .01, .12, -.01, .135, -.01, .96, .01, .975, .045, 1.0, .045, 1.05, .02, 1.07 });
            foreach (var n in new[] { t, o, t * -1, o * -1 }) Border(gold, new Frame(foot + n * (h - .012), V3.Cross(Up, n), Up), n, .06 - h, h - .06, .22, .87, .022, .012);
            HallMason.Pier(gold, foot, t, Up, o, h, h, new[] { -.02, .945, .02, .95, .02, .975, -.02, .98 }, 38, false);
            double y = 1.07, top = ChainTop - DaisTop;
            HallMason.Lathe(gold, foot, t, Up, o, new[]
            {
                .17, y, .17, y + .05, .13, y + .09, .11, y + .2, .14, y + .3, .15, y + .4, .12, y + .52, .07, y + .62, .085, y + .66, .085, y + .7, .06, y + .74,
                .062, y + 1.4, .056, y + 2.05, .08, y + 2.1, .08, y + 2.15, .055, y + 2.2, .05, y + 2.9, .075, y + 2.96, .12, y + 3.08, .13, y + 3.16, .09, y + 3.26, .05, y + 3.34, .05, top + .12,
            }, 14, 50);
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * i / 4;
                V3 q = t * Math.Cos(a) + o * Math.Sin(a);
                Leaf(gold, foot + Up * (y + .74) + q * .055, q, V3.Cross(Up, q), .3, .05, .09);
            }
            HallMason.Ball(gold, foot + Up * top, .11, 12, 6);
            CrownLantern(gold, globe, foot + Up * (top + .1), t, o, 1.7, true);
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * (i + .5) / 4;
                V3 q = t * Math.Cos(a) + o * Math.Sin(a);
                Drop(crystal, foot + Up * (y + 3.1) + q * .125, .85);
            }
        }

        // ------------------------------------------------------------------ the panes

        // The inner sides of a pane's frame and the ledge it lies on, metres from the pane's middle. Tray leaves them out, the
        // pane standing before them; but round a gap a frame without them has no far sides at all. The game shows them while
        // the pane is gone (GuessBridge.Show).
        public static Part EmptyFrame()
        {
            var p = new Part { Name = "Crystal empty frame fx", Kind = Kind.Gold };
            const double h = PaneSize * .5;
            HallMason.Sweep(p, Rectangle(-h, h, -h, h, PaneThick * .5), new[] { .004, -.018, .002, -.3, -.034, -.306, -.034, -.34, -.012, -.345 }, true);
            return p;
        }

        // One square of crystal, metres from its middle: flat to stand on and cut like a stone to the light - its facets
        // lean by their normals only - with a slanted edge inside the collider's box.
        public static Part Pane()
        {
            var p = new Part { Name = "Crystal pane", Kind = Kind.Lustre };
            const double h = PaneSize * .5, t = PaneThick * .5, e = .035;
            V3 e1 = HallMason.X, e2 = HallMason.Z;
            // the table and its star
            Func<double, double, V3> At = (r, a) => e1 * (r * Math.Cos(a)) + e2 * (r * Math.Sin(a)) + Up * t;
            Action<V3, V3, V3, V3> Facet = (a, b, c, lean) =>
            {
                V3 n = (Up + lean).Unit;
                p.Tri(p.Point(a, n), p.Point(b, n), p.Point(c, n));
            };
            const double r1 = .36, r2 = .6;
            double q = h - e;
            V3 mid = Up * t;
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * i / 4, w = Math.PI / 8;
                V3 a0 = At(r1, a - w), a1 = At(r1, a + w), star = At(r2, a);
                V3 o = e1 * Math.Cos(a) + e2 * Math.Sin(a), o1 = e1 * Math.Cos(a + w) + e2 * Math.Sin(a + w);
                Facet(mid, a0, a1, new V3());
                Facet(a0, star, a1, o * .13);
                // out to the square's edge: a kite between two points of the star
                V3 next = At(r2, a + 2 * w);
                Func<double, V3> Edge = f =>
                {
                    double k = q / Math.Max(Math.Abs(Math.Cos(f)), Math.Abs(Math.Sin(f)));
                    return At(k, f);
                };
                V3 g = Edge(a), g1 = Edge(a + w), g2 = Edge(a + 2 * w);
                Facet(a1, star, g1, o * -.07 + o1 * .12);
                Facet(a1, g1, next, o1 * .2 - o * .05);
                Facet(star, g, g1, o * .24);
                Facet(next, g1, g2, (e1 * Math.Cos(a + 2 * w) + e2 * Math.Sin(a + 2 * w)) * .24);
            }
            // the slanted edge, the sides, the underside
            for (int i = 0; i < 4; i++)
            {
                V3 o = i % 2 == 0 ? e1 : e2, s = i % 2 == 0 ? e2 : e1;
                if (i >= 2) o = o * -1;
                p.Quad(o * q - s * q + Up * t, o * q + s * q + Up * t, o * h + s * h + Up * (t - e), o * h - s * h + Up * (t - e), o + Up);
                p.Quad(o * h - s * h + Up * (t - e), o * h + s * h + Up * (t - e), o * h + s * h - Up * (t - e), o * h - s * h - Up * (t - e), o);
                p.Quad(o * h - s * h - Up * (t - e), o * h + s * h - Up * (t - e), o * q + s * q - Up * t, o * q - s * q - Up * t, o - Up);
            }
            // under it a cut boss
            for (int i = 0; i < 8; i++)
            {
                double a = Math.PI * i / 4, w = Math.PI / 4;
                Func<double, V3> Edge = f => { double k = q / Math.Max(Math.Abs(Math.Cos(f)), Math.Abs(Math.Sin(f))); return e1 * (k * Math.Cos(f)) + e2 * (k * Math.Sin(f)) - Up * t; };
                V3 o = e1 * Math.Cos(a + w * .5) + e2 * Math.Sin(a + w * .5), n = (Down + o * .22).Unit;
                p.Tri(p.Point(Up * -t, n), p.Point(Edge(a), n), p.Point(Edge(a + w), n));
            }
            return p;
        }
    }
}

using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The side of the chandeliers' landing that looks into the round hall, and the foot of the curving stair beside it, for the
    // hall's still picture (R1203). JY's hall (R1197) leaves them bare, being out of sight in its approved picture: a grey box
    // twelve metres high that the round climb looks at all the way. "'대계단 현관홀'이란 컨셉에서, 계단에 난간이 없이 바닥만 있는건
    // 외관상 어색해" (the user, 12-26) and yet no railing (12-27): so what carries the floor gets to look the part. The drum's own
    // order runs on round it - arches let into the wall, its courses and its belt at the same heights, an attic over them - and
    // the curving stair's cornice begins at the landing's far corner.
    //
    // Let into the wall or at most 18 cm before it (27 at the corner's pier), and all of it under the floors' edges: nothing for a
    // pawn to notice.
    public static partial class StairHallRegalia
    {
        // GrandStairHallBuilder.CentralLanding's north side and SpiralFootNorth (keep in step); the foot's own face runs on under
        // the stair, where its cornice and its arches have ended.
        public const double LandingWest = -14, LandingNorth = 66, FootWest = 4, FootNorth = 68.39, FootEast = 15.5;
        const double Corner = -14.29, CornerIn = -13.45, CornerSouth = 65.6, FootIn = 4.8, StairFrom = 11.815, TerraceLow = -2.78, Proud = .045, Break = .09;
        const double UnderBelt = BeltLow + .045, AtticLow = BeltY + .165, AtticHigh = 6.775;      // up to the belt, and from its top to the cornice's foot: a hair inside them

        public static List<Part> Terrace()
        {
            var s = new Set();
            var stone = s.New("Terrace wall", Kind.Stone);
            var gold = s.New("Terrace gilding", Kind.Gold);
            var dark = s.New("Terrace panels", Kind.Porphyry);
            V3 north = HallMason.Z, west = HallMason.X * -1;
            // the arches: six under the landing, one round the corner, three under the stair's foot
            Row(stone, gold, dark, new V3(CornerIn, 0, LandingNorth), new V3(FootWest, 0, LandingNorth), north, 6, 1.0);
            Row(stone, gold, dark, new V3(FootWest, 0, LandingNorth), new V3(FootWest, 0, FootNorth - (FootIn - FootWest)), west, 1, .5);
            Row(stone, gold, dark, new V3(FootIn, 0, FootNorth), new V3(StairFrom, 0, FootNorth), north, 3, .82);
            var under = Flat(new V3((StairFrom + FootEast) * .5, 0, FootNorth), north);
            double half = (FootEast - StairFrom) * .5;
            foreach (var (from, to) in new[] { (TerraceLow, LowSill + CourseFoot), (LowSill + SillTop, LowHead + CourseFoot), (LowHead + HeadTop, UnderBelt), (AtticLow, 7.985) })
                Face(stone, under, -half, half, from, to);
            // the two corners: where JY's brick side ends, and the one the stair's foot turns
            Angle(stone, gold, Corner, CornerIn, CornerSouth, LandingNorth + Break + Proud);
            Angle(stone, gold, FootWest - Proud, FootIn, FootNorth - (FootIn - FootWest), FootNorth + Proud);
            // what runs along all of it: a plinth, the drum's courses, its belt not as deep
            Moulding(stone, gold, -4, new[] { .1, 0, .1, .42, .06, .5, .06, .92, .1, .98, .1, 1.06, .05, 1.14, .02, 1.22, -.03, 1.25 }, .06, .96, .02);
            Moulding(stone, gold, LowSill, SillCourse, .1, .125, .028);
            Moulding(stone, gold, LowHead, HeadCourse, .1, .2, .028);
            Moulding(stone, gold, BeltLow, new[] { -.03, 0, .06, .1, .06, .2, .13, .3, .13, .52, .18, .56, .18, .66, .1, .74, -.03, .78 }, .055, .15, .035);
            // the stair's cornice, from the far corner to where the stair has its own: JY's stair begins a hand further in than the
            // walked one and runs into it within three degrees. Beside JY's brick it stands as little proud of the pier as JY's own
            // mouldings do, and a capstone closes the pier over it
            var way = new List<Frame>();
            RoundPier(way, 8, .35);
            HallMason.Plate(stone, new Frame(new V3(-14.11, 7.85, 65.905), HallMason.X, HallMason.Z), Up, new[] { -.13, -.255, .13, -.255, .13, .255, -.13, .255 }, .055, .012);
            HallMason.Corner(way, new V3(FootWest, 8, LandingNorth), north, west);
            HallMason.Corner(way, new V3(FootWest, 8, FootNorth), west, north);
            HallMason.Corner(way, new V3(StairFrom, 8, FootNorth), north, Out(Curving.A) * -1);
            foreach (var at in new[] { (Phi: 297.75, R: 26.374), (Phi: 298.81, R: 26.352), (Phi: 299.6, R: Curving.Inner(299.6) + .01) })
                way.Add(new Frame(Polar(at.Phi, at.R, Curving.Top(at.Phi)), Out(at.Phi) * -1, Up));
            HallMason.Sweep(stone, way, Deep, false, 38, true);
            HallMason.Sweep(gold, way, CorniceBead, false, 70);
            // the floor's own edge over it
            Lip(stone, new V3(LandingWest - LipOut, 0, LandingNorth), new V3(FootWest, 0, LandingNorth), north);
            Lip(stone, new V3(FootWest, 0, LandingNorth), new V3(FootWest, 0, FootNorth + LipOut), west, .061);
            Lip(stone, new V3(FootWest - LipOut, 0, FootNorth), new V3(StairFrom, 0, FootNorth), north);
            foreach (int e in new[] { -1, 1 }) Lip(stone, new V3(e * -LandingWest, 0, 51), new V3(e * -LandingWest, 0, LandingNorth + LipOut), HallMason.X * e);
            return s.Parts;
        }

        // A finger's edge of the floor along a side of it, up from the cornice and over the rims of JY's slabs: they are a millimetre or
        // two lower than their faces, black, and a dotted line from a few steps off. On the foot's west side the slabs themselves begin two
        // fingers further in.
        const double LipOut = .02;

        static void Lip(Part stone, V3 from, V3 to, V3 o, double root = Rooted)
        {
            double half = (to - from).Length * .5;
            Raised(stone, Flat((from + to) * .5, o), -half, half, 7.86, L, -root, LipOut);
        }

        // A flat wall, x metres along it from `at`.
        static Wall Flat(V3 at, V3 o)
        {
            V3 t = V3.Cross(o, Up);
            return new Wall { P = (x, y, d) => at + t * x + o * d + Up * y, O = x => o, T = x => t, Piece = double.PositiveInfinity };
        }

        // `n` bays between two places of a wall: an arch of radius r in each, the attic over it, a pilaster between it and the next.
        static void Row(Part stone, Part gold, Part dark, V3 from, V3 to, V3 o, int n, double r)
        {
            double wide = (to - from).Length / n;
            V3 step = (to - from) * (1.0 / n);
            for (int i = 0; i < n; i++)
            {
                var w = Flat(from + step * (i + .5), o);
                double half = wide * .5, beside = n > 1 ? r + .18 : half;             // a pilaster begins there
                Bay(stone, gold, dark, w, half, TerraceLow, LowSill, -.5, 3.22 - r, r, LowHead, UnderBelt, i % 2 == 1, n > 1 ? beside : 0);
                // the attic
                Setting(stone, w, -beside, beside, AtticLow, AtticHigh, -r, r, BeltTop + .19, 6.62);
                Face(stone, w, .07 - r, r - .07, BeltTop + .26, 6.55);
                if (n > 1) { Face(stone, w, -half, -beside, AtticLow, AtticHigh); Face(stone, w, beside, half, AtticLow, AtticHigh); }
                Framed(stone, w, -r, r, BeltTop + .19, 6.62, .07, .05);
                Framed(gold, w, -r + .1, r - .1, BeltTop + .29, 6.52, .028, .025);
                Roundel(gold, dark, w.P(0, (BeltTop + .19 + 6.62) * .5, 0), o, w.T(0), Up, .2);
                // roundels in the frieze, one over the arch and one over what stands beside it
                Roundel(gold, dark, w.P(0, 7.2, .02), o, w.T(0), Up, .16);
                if (i + 1 == n) break;
                var p = Flat(from + step * (i + 1), o);
                double k = half - r - .17;
                Roundel(gold, dark, p.P(0, 7.2, .02), o, p.T(0), Up, .16);
                Pilaster(stone, gold, p, k);
            }
        }

        // Between two arches: a flat pilaster with a gilt line round its face, on the attic too.
        static void Pilaster(Part stone, Part gold, Wall w, double k)
        {
            Raised(stone, w, -k, k, -.62, 3.64, -Rooted, .05);
            Raised(stone, w, -k, k, BeltTop - .02, 6.8, -Rooted, .05);
            Lines(gold, w, k - .09, .05);
        }

        static void Lines(Part gold, Wall w, double k, double from)
        {
            var face = new Wall { P = (x, y, d) => w.P(x, y, from + d), O = w.O, T = w.T };
            Framed(gold, face, -k, k, -.42, 3.42, .026, .016);
            Framed(gold, face, -k, k, BeltTop + .19, 6.62, .026, .016);
        }

        // A corner's pier, x0..x1 by z0..z1, a hand proud of the arches' wall.
        static void Angle(Part stone, Part gold, double x0, double x1, double z0, double z1)
        {
            const double y0 = TerraceLow - .1, y1 = 6.79;
            HallMason.Block(stone, new V3((x0 + x1) * .5, (y0 + y1) * .5, (z0 + z1) * .5), HallMason.X * ((x1 - x0) * .5), Up * ((y1 - y0) * .5), HallMason.Z * ((z1 - z0) * .5));
            Lines(gold, Flat(new V3((x0 + x1) * .5, 0, z1), HallMason.Z), (x1 - x0) * .5 - .14, 0);
            Lines(gold, Flat(new V3(x0, 0, (z0 + z1) * .5), HallMason.X * -1), (z1 - z0) * .5 - .1, 0);
        }

        // A moulding along the whole of it with its foot at y; a gilt bead `d` out and `v` up its outline.
        static void Moulding(Part stone, Part gold, double y, double[] line, double d, double v, double bead)
        {
            V3 north = HallMason.Z, west = HallMason.X * -1;
            var way = new List<Frame>();
            RoundPier(way, y, 1);
            HallMason.Corner(way, new V3(FootWest, y, LandingNorth), north, west);
            HallMason.Corner(way, new V3(FootWest, y, FootNorth), west, north);
            way.Add(new Frame(new V3(FootEast, y, FootNorth), north, Up));
            HallMason.Sweep(stone, way, line, false, 38, true);
            HallMason.Sweep(gold, way, HallMason.Arc(d, v, bead, bead, -180, 180, 5), false, 80);
        }

        // A moulding's way round the far corner's pier, out of JY's brick side: `little` of it stands out on the south and the west.
        // On the north it breaks forward with the pier, and JY's gilt moulding, which runs 14 cm past the corner, ends inside it.
        static void RoundPier(List<Frame> way, double y, double little)
        {
            V3 north = HallMason.Z, west = HallMason.X * -1;
            way.Add(new Frame(new V3(LandingWest, y, CornerSouth), north * -little, Up, north * (-1 / little)));
            HallMason.Corner(way, new V3(Corner, y, CornerSouth), north * -1, west, little, little);
            HallMason.Corner(way, new V3(Corner, y, LandingNorth + Break), west, north, little, 1);
            HallMason.Corner(way, new V3(CornerIn, y, LandingNorth + Break), north, west * -1);
            HallMason.Corner(way, new V3(CornerIn, y, LandingNorth), west * -1, north);
        }
    }
}

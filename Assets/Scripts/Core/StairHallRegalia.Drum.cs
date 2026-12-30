using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The drum the royal dais stands on, for the hall's still picture (R1203). In JY's hall (R1197) it is a bare round wall
    // eighteen metres high in the middle of everything the round climb looks at ("둥글게 올라가는 구간도 좋은데, 바닥만 덩그러니
    // 있어서 외관상 이상해", the user, 12-26): here it gets two storeys of blind arches let into it, dark red marble in gilt
    // frames with the queen's crown, panels under them and a frieze over them, the ribs' belt between the storeys.
    //
    // Arches in the wall and nothing standing before it: "원형 기둥에 기둥으로 된 것들 지워" (R823).
    // Only the still picture has it (StairHallRegalia.Still): it is a wall with holes in it, and the older hall's drum is
    // whole behind it.
    public static partial class StairHallRegalia
    {
        // The drum's face: between JY's foot moulding and the cornice, let 3 cm into both.
        const double DrumLow = -2.78, DrumHigh = 14.43, BeltLow = BeltY - .6, BeltTop = BeltY + .15;

        // Where the string courses run, under and over the arches.
        const double LowSill = -.86, LowHead = 3.62, HighSill = 7.4, HighHead = 12.98;

        public static List<Part> Drum()
        {
            var s = new Set();
            var stone = s.New("Drum wall", Kind.Stone);
            var gold = s.New("Drum gilding", Kind.Gold);
            var dark = s.New("Drum panels", Kind.Porphyry);
            // a bay between every two ribs, and as broad ones round the side that has none
            var at = new List<double>(RibAngles) { 723 };
            const int free = 17;
            for (int i = 1; i <= free; i++) at.Add(723 + (RibAngles[0] + 360 - 723) * i / free);
            for (int i = 0; i + 1 < at.Count; i++)
            {
                double m = (at[i] + at[i + 1]) * .5, half = (at[i + 1] - at[i]) * .5 * Math.PI / 180 * DrumRadius;
                bool rib = i <= RibAngles.Length;           // a rib's foot takes its share of the bay above the belt
                Bay(stone, gold, dark, DrumAt(m), half, DrumLow, LowSill, -.5, 2.62, Math.Min(.6, half - .24), LowHead, BeltLow + .012, false);
                Bay(stone, gold, dark, DrumAt(m), half, BeltTop, HighSill, 7.75, 11.9, Math.Min(.62, half - (rib ? .34 : .24)), HighHead, DrumHigh, i % 2 == 0);
            }
            foreach (var y in new[] { LowSill, HighSill }) Course(stone, gold, y, SillCourse, .125);
            foreach (var y in new[] { LowHead, HighHead }) Course(stone, gold, y, HeadCourse, .2);
            return s.Parts;
        }

        // Their outlines, and where on the wall they begin and end, a hair inside them.
        static readonly double[] SillCourse = { -.03, 0, .04, .015, .055, .06, .055, .1, .11, .15, .11, .21, .06, .25, -.03, .26 };
        static readonly double[] HeadCourse = { -.03, 0, .05, .02, .05, .07, .09, .11, .12, .17, .12, .23, .04, .27, -.03, .28 };
        const double CourseFoot = .012, SillTop = .25, HeadTop = .27;

        // A moulding round the drum at y, with a gilt bead `bead` over its foot.
        static void Course(Part stone, Part gold, double y, double[] line, double bead)
        {
            var hub = new V3(StairHallEasyRules.HubX, y, StairHallEasyRules.HubZ);
            var ring = new double[line.Length];
            for (int i = 0; i < line.Length; i += 2) { ring[i] = DrumRadius + line[i]; ring[i + 1] = line[i + 1]; }
            HallMason.Lathe(stone, hub, ring, 72);
            HallMason.Ring(gold, hub + Up * bead, HallMason.X, Up, HallMason.Z, DrumRadius + .1, .028, 72, 4);
        }

        // A wall that gets arches let into it: P a place on it, x metres along it from the bay's middle, y up and d out of its
        // face; O its way out and T its way along there. A round one is laid in flat pieces that meet every `Piece` metres from the
        // bay's middle, the same on all it is made of, or one would look in between two of them.
        sealed class Wall
        {
            public Func<double, double, double, V3> P;
            public Func<double, V3> O, T;
            public double Piece = .25;
        }

        static Wall DrumAt(double m)
        {
            const double turn = 180 / Math.PI / DrumRadius;
            return new Wall { P = (x, y, d) => Polar(m + x * turn, DrumRadius + d, y), O = x => Out(m + x * turn), T = x => On(m + x * turn) };
        }

        // One bay from y0 to y1: a panel up to the course at `low`, a blind arch from `sill` to `spring` and `r` over it, the course at
        // `high` and a roundel in the frieze. `beside` is where a pilaster stands next to the arch, 0 if none does.
        //
        // The wall is laid in pieces between what stands on it. The hall's light is baked into corners (regalia/bake.py): with corners
        // along every moulding their shade lies evenly on the wall; where long thin pieces ran on under them it was a comb.
        static void Bay(Part stone, Part gold, Part dark, Wall w, double half, double y0, double low, double sill, double spring, double r, double high, double y1, bool crowned, double beside = 0)
        {
            const double deep = .24;
            int n = r > .8 ? 20 : crowned || y0 > 0 ? 14 : 12;
            Func<int, double> X = k => -r * Math.Cos(Math.PI * k / n), Y = k => spring + r * Math.Sin(Math.PI * k / n);
            var P = w.P;
            double foot = y0 + (y0 < 0 ? .22 : .3), top = sill - .62, wide = half - .3;       // the panel's frame
            Setting(stone, w, -half, half, y0, low + CourseFoot, -wide, wide, foot, top);
            Face(stone, w, .07 - wide, wide - .07, foot + .07, top - .07);
            double from = low + SillTop, to = high + CourseFoot, round = r + .14;             // the arch's moulding ends a hair further out
            Face(stone, w, -round, round, from, sill);
            foreach (var (a, b) in beside > 0 ? new[] { (round, beside), (beside, half) } : new[] { (round, half) })
                foreach (var (c, d) in new[] { (from, sill), (sill, spring), (spring, to) })
                {
                    Face(stone, w, -b, -a, c, d);
                    Face(stone, w, a, b, c, d);
                }
            for (int k = 0; k < n; k++)
            {
                double s = round / r, a = X(k) * s, b = X(k + 1) * s;
                Curved(stone, P(a, spring + (Y(k) - spring) * s, 0), P(b, spring + (Y(k + 1) - spring) * s, 0), P(b, to, 0), P(a, to, 0), w.O(a), w.O(b));
            }
            Face(stone, w, -half, half, high + HeadTop, y1);
            // its field, and the reveal round it
            for (int k = 0; k < n; k++)
                Curved(dark, P(X(k), sill, -deep), P(X(k + 1), sill, -deep), P(X(k + 1), Y(k + 1), -deep), P(X(k), Y(k), -deep), w.O(X(k)), w.O(X(k + 1)));
            for (int e = -1; e <= 1; e += 2) stone.Quad(P(e * r, sill, 0), P(e * r, sill, -deep), P(e * r, spring, -deep), P(e * r, spring, 0), w.T(0) * -e);
            Raised(stone, w, -r - .165, r + .165, sill - .06, sill, -deep - .02, .085);        // a sill, which the arch's moulding stands on
            var vault = new V3[n + 1, 2];
            for (int k = 0; k <= n; k++) { vault[k, 0] = P(X(k), Y(k), 0); vault[k, 1] = P(X(k), Y(k), -deep); }
            var centre = P(0, spring, 0);
            stone.Sheet(vault, q => centre - q);
            // the moulding round the arch, a gilt bead inside it and a gilt line on the field
            var ring = new List<Frame> { new Frame(P(-r, sill, 0), w.O(-r), w.T(-r) * -1) };
            var line = new List<Frame> { new Frame(P(-r + .1, sill + .1, -deep), w.O(-r), w.T(-r)) };
            for (int k = 0; k <= n; k++)
            {
                double a = Math.PI * k / n;
                V3 away = w.T(X(k)) * -Math.Cos(a) + Up * Math.Sin(a);
                ring.Add(new Frame(P(X(k), Y(k), 0), w.O(X(k)), away));
                line.Add(new Frame(P(-(r - .1) * Math.Cos(a), spring + (r - .1) * Math.Sin(a), -deep), w.O(X(k)), away * -1));
            }
            ring.Add(new Frame(P(r, sill, 0), w.O(r), w.T(r)));
            line.Add(new Frame(P(r - .1, sill + .1, -deep), w.O(r), w.T(r) * -1));
            HallMason.Sweep(stone, ring, new[] { -.02, 0, .045, 0, .055, .035, .055, .1, .03, .135, -.01, .15 }, false, 38, true);
            HallMason.Sweep(gold, ring, new[] { .045, .008, .075, .012, .075, .042, .05, .048 }, false, 60, true);
            HallMason.Sweep(gold, line, new[] { 0, 0, .022, .004, .022, .04, 0, .044 }, false, 60);
            Raised(gold, w, -r + .1, r - .1, sill + .1, sill + .144, -deep - Rooted, -deep + .022);
            Keystone(stone, gold, P(0, spring + r, 0), w.O(0), w.T(0), .1, .15, .33);
            // the panel under it
            Framed(stone, w, -wide, wide, foot, top, .07, .05);
            Framed(gold, w, -wide + .1, wide - .1, foot + .1, top - .1, .028, .025);
            // and the frieze over it
            double mid = (spring + r + .75 + y1) * .5 + .02;
            V3 o = w.O(0), u = w.T(0);
            HallMason.Lathe(dark, P(0, mid, .004), u, o, Up, new[] { .17, 0, .15, .02, 0, .03 }, 12, 10);
            HallMason.Lathe(gold, P(0, mid, .004), u, o, Up, HallMason.Arc(.185, 0, .036, .04, 0, 180, 3), 12, 80);
            HallMason.Ball(gold, P(0, mid, .035), .05, 6, 3);
            // her crown on the upper arches, every second one; a gilt lozenge on the others
            var f = new Frame(P(0, spring - .2, -deep), u, Up);
            if (crowned) Crown(gold, dark, f, o, r * .62, false);
            else
            {
                double k = r * .3;
                HallMason.Plate(gold, f, o, new[] { 0, -k * 1.7, k, 0, 0, k * 1.7, -k, 0 }, .035, .012);
                HallMason.Ball(gold, f.At + o * .04, k * .34, 6, 3);
            }
        }

        // A face of the wall between two places on it, turned with it.
        static void Curved(Part p, V3 a, V3 b, V3 c, V3 d, V3 na, V3 nb)
        {
            int i = p.Point(a, na), j = p.Point(b, nb), k = p.Point(c, nb), l = p.Point(d, na);
            p.Tri(i, j, k);
            p.Tri(i, k, l);
        }

        // A piece of the wall's face, a hair over the next one's edge all round.
        static void Face(Part p, Wall w, double x0, double x1, double y0, double y1)
        {
            const double over = .002;
            x0 -= over; x1 += over; y0 -= over; y1 += over;
            for (double a = x0, b; a < x1; a = b)
            {
                b = (Math.Floor(a / w.Piece + 1e-6) + 1) * w.Piece;
                if (b > x1 - .01) b = x1;
                Curved(p, w.P(a, y0, 0), w.P(b, y0, 0), w.P(b, y1, 0), w.P(a, y1, 0), w.O(a), w.O(b));
            }
        }

        // The same without a..b by c..d, where something stands on it or in it.
        static void Setting(Part p, Wall w, double x0, double x1, double y0, double y1, double a, double b, double c, double d)
        {
            double[] x = { x0, a, b, x1 }, y = { y0, c, d, y1 };
            for (int i = 0; i < 9; i++)
                if (i != 4) Face(p, w, x[i % 3], x[i % 3 + 1], y[i / 3], y[i / 3 + 1]);
        }

        // A slab on the wall's face, x0..x1 along it and y0..y1 up, from d0 out to d1.
        static void Raised(Part p, Wall w, double x0, double x1, double y0, double y1, double d0, double d1)
        {
            int n = Math.Max(1, (int)Math.Ceiling((x1 - x0) / .45));
            for (int i = 0; i < n; i++)
            {
                double a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n;
                V3 na = w.O(a), nb = w.O(b);
                Curved(p, w.P(a, y0, d1), w.P(b, y0, d1), w.P(b, y1, d1), w.P(a, y1, d1), na, nb);
                p.Quad(w.P(a, y0, d0), w.P(b, y0, d0), w.P(b, y0, d1), w.P(a, y0, d1), Down);
                p.Quad(w.P(a, y1, d0), w.P(b, y1, d0), w.P(b, y1, d1), w.P(a, y1, d1), Up);
            }
            p.Quad(w.P(x0, y0, d0), w.P(x0, y1, d0), w.P(x0, y1, d1), w.P(x0, y0, d1), w.T(x0) * -1);
            p.Quad(w.P(x1, y0, d0), w.P(x1, y1, d0), w.P(x1, y1, d1), w.P(x1, y0, d1), w.T(x1));
        }

        // A flat frame on it, `broad` broad, its sides a little way into the wall.
        const double Rooted = .02;

        static void Framed(Part p, Wall w, double x0, double x1, double y0, double y1, double broad, double d)
        {
            Raised(p, w, x0, x1, y0, y0 + broad, -Rooted, d);
            Raised(p, w, x0, x1, y1 - broad, y1, -Rooted, d);
            Raised(p, w, x0, x0 + broad, y0 + broad, y1 - broad, -Rooted, d);
            Raised(p, w, x1 - broad, x1, y0 + broad, y1 - broad, -Rooted, d);
        }

        // ------------------------------------------------------------------ small faults of the hall's file

        // They showed in Unity (12-28), and looking straight down on all of the hall's floors found the rest. They are covered, each with the
        // stuff that was meant to be there: the file is JY's, and 34 MB. Only the still picture has them.
        public static List<Part> Mends()
        {
            var s = new Set();
            // The dais's floor ends in the same face as the stone under its edge, and the slabs' black rims came through in dashes: a fillet
            // over both, all round but for the doorstep's mouth.
            var stone = s.New("Mended dais edge", Kind.Stone);
            Func<double, double> Turn = z => Math.Asin((z - StairHallEasyRules.HubZ) / DrumRadius) * 180 / Math.PI;
            double from = Turn(StepNorth + .006), to = 360 + Turn(StepSouth - .006);
            const int pieces = 132;
            var way = new List<Frame>();
            for (int i = 0; i <= pieces; i++)
            {
                double phi = from + (to - from) * i / pieces;
                way.Add(new Frame(Polar(phi, DrumRadius, DaisTop), Out(phi), Up));
            }
            HallMason.Sweep(stone, way, new[] { -.005, -.05, .015, -.05, .015, -.003, .012, 0, -Rooted, 0 });
            // The three velvet rounds in the wall under the balcony lie in the very face of its marble and flickered through and through:
            // the same velvet a centimetre before it, from under its gilt boss out into its gilt ring.
            var velvet = s.New("Mended velvet", Kind.Velvet);
            V3 o = HallMason.Z * -1;
            foreach (double x in new[] { -5.0, 0, 5 }) HallMason.Lathe(velvet, new V3(x, 11.72, 120.96), V3.Cross(o, Up), o, Up, new[] { .486, 0, .46, 0, .35, 0, .2, 0 }, 32);
            // Here and there a slab is missing and the plain dark stone under the floors shows, for the most part where something stands or runs
            // over the slab's other half: marble, thinner than a coin.
            var floor = s.New("Mended slabs", Kind.Floor);
            const double thin = .0025, landing = StairHallVault.LandingFloor + thin;
            // Along the foot of the round way one walks up to them, so they lie lower, and none runs on under the way where that is still low: it
            // rises only 5 cm in a metre, and marble under it lay on its first hand's breadth (seen in Unity, 12-28).
            const double low = StairHallVault.LandingFloor + .0005;
            Marble(floor, low, 12.064, 68.064, 12.194, 68.064, 12.149, 68.149);
            // Of two slabs there a whole corner is in sight, and the joints round it are open: the way's white and gold shone up through them (seen
            // in Unity, 12-29). Marble over the joints too, out to the next slabs' tops: their light and their joints come with the light of the
            // slab south of them (bake.py, lent).
            var corners = s.New("Mended corners", Kind.Floor);
            Marble(corners, low, 12.993, 65.993, 13.251, 65.993, 12.993, 66.497);
            Marble(corners, low, 15.007, 64.993, 15.493, 64.993, 15.493, 65.45, 15.007, 65.45);
            // round the feet of the first stair's upper newels
            foreach (int e in new[] { -1, 1 })
            {
                double far = e < 0 ? 8.07 : 7.985;
                Marble(floor, landing, e * 7.795, 51.85, e * far, 51.85, e * far, 52.059, e * 7.795, 52.059);
                Marble(floor, landing, e * 7.795, 51.17, e * 7.82, 51.17, e * 7.82, 51.85, e * 7.795, 51.85);
                Marble(floor, landing, e * 7.795, 50.995, e * 7.945, 50.995, e * 7.945, 51.17, e * 7.795, 51.17);
            }
            // the threshold of the hall, and a wedge on the dais beside the doorstep
            Marble(floor, thin, -6, -12.012, 6, -12.012, 6, -11.918, -6, -11.918);
            Marble(floor, DaisTop + thin, 7.66, 93.35, 7.869, 93.35, 7.869, 93.394, 7.66, 93.357);
            // On the doorstep slabs of the dais and of the stair lie in one face, some of them lit as if they were still covered: two whole
            // slabs in its frame, their edges under the inlay.
            const double under = .005;
            foreach (var (south, north) in new[] { (StepSouth + StepInside, StepNose - StepHalf), (StepNose + StepHalf, StepNorth - StepInside) })
            {
                var slab = new V3[4, 7];
                for (int i = 0; i < 4; i++)
                {
                    double z = south - under + (north - south + 2 * under) * i / 3;
                    V3 west = OnRing(z, 7.14), east = new V3(StepEast - StepInside + under, DaisTop, z);
                    for (int k = 0; k < 7; k++) slab[i, k] = west + (east - west) * (k / 6.0) + Up * thin;
                }
                floor.Sheet(slab, p => Up);
            }
            return s.Parts;
        }

        // A flat piece at height y, its corners x, z in order round it.
        static void Marble(Part p, double y, params double[] xz)
        {
            Func<int, V3> At = i => new V3(xz[i % xz.Length], y, xz[(i + 1) % xz.Length]);
            p.Quad(At(0), At(2), At(4), At(6), Up);
        }

        // ------------------------------------------------------------------ the still picture

        // Everything of the reception that never moves, for the hall's still picture: ArtSource/PawnRush/GrandStairHall/regalia
        // bakes the hall's light into it (Resources/PawnRushGrandStairHall/Look3/Hall3_Regalia.cfhall) and the game shows that
        // instead of the same parts (GrandStairHallPicture.Receive). What moves, swings, burns or breaks stays the game's: the
        // floating stones' columns, the bridge's chains, crystals, candles and panes.
        // By the piece of the picture each part goes into: the balustrade fine and plain (from afar, as the game's own), what
        // lies in the floors, what stands round the hub, the landing's side, the bridge.
        public static List<KeyValuePair<string, Part>> Still()
        {
            var all = new List<KeyValuePair<string, Part>>();
            Action<string, List<Part>> Add = (piece, parts) =>
            {
                foreach (var p in parts) if (InPicture(p.Name)) all.Add(new KeyValuePair<string, Part>(piece, p));
            };
            Add("landing near", Landing(true));
            Add("landing far", Landing(false));
            Add("inlays", Inlay());
            Add("inlays", DaisInlay());
            Add("round", Spiral());
            Add("round", Drum());
            Add("terrace", Terrace());
            Add("crystal", Bridge());
            foreach (var p in Mends()) all.Add(new KeyValuePair<string, Part>(p.Kind == Kind.Stone ? "round" : "inlays", p));
            return all;
        }

        // The same by name, for what the game has laid: what the picture holds, what of that throws a shadow worth having (the
        // picture throws none), and what covers holes and bare walls the older hall alone has.
        static readonly string[] Pictured =
        {
            "Landing parapet", "Landing flowers", "Landing inlay", "Dais inlay", "Hall arcade", "Hall bridge", "Hall fans", "Hall drum", "Hall cornice",
            "Pad column collars", "Drum ", "Terrace ", "Mended ", "Crystal bridge bases", "Crystal bridge gilding", "Crystal bridge lanterns",
        };
        static readonly string[] Shading =
        {
            "Landing parapet", "Landing flowers shade", "Hall arcade", "Hall bridge", "Hall fans", "Hall drum ribs", "Hall cornices", "Pad column collars", "Crystal bridge bases",
            "Crystal bridge gilding",
        };
        static readonly string[] Older = { "Hall wall ", "Dais doorstep" };

        public static bool InPicture(string part) => Begins(part, Pictured);
        public static bool ShadesPicture(string part) => Array.IndexOf(Shading, part) >= 0;
        public static bool OlderHallOnly(string part) => Begins(part, Older);

        static bool Begins(string part, string[] names)
        {
            foreach (string n in names) if (part.StartsWith(n, StringComparison.Ordinal)) return true;
            return false;
        }
    }
}

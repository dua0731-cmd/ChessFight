using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    using V3 = StairHallVault.V3;
    using Part = StairHallVault.Part;
    using Kind = StairHallVault.Kind;
    using Frame = HallMason.Frame;

    // The drum the royal dais stands on, for the hall's still picture (R1200). In JY's hall (R1197) it is a bare round wall
    // eighteen metres high in the middle of everything the round climb looks at ("둥글게 올라가는 구간도 좋은데, 바닥만 덩그러니
    // 있어서 외관상 이상해", the user, 12-26): here it gets two storeys of blind arches let into it, dark red marble in gilt
    // frames with the queen's crown, panels under them and a frieze over them, the ribs' belt between the storeys.
    //
    // Arches in the wall and nothing standing before it: "원형 기둥에 기둥으로 된 것들 지워" (R823).
    // Only the still picture has it (StairHallRegalia.Still): it is a wall with holes in it, and the older hall's drum is
    // whole behind it.
    public static partial class StairHallRegalia
    {
        // The drum's face: between JY's foot moulding and his cornice, let 3 cm into both.
        const double DrumLow = -2.78, DrumHigh = 14.43, BeltLow = BeltY - .6, BeltTop = BeltY + .15;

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
                Bay(stone, gold, dark, m, half, DrumLow, BeltLow, -.5, 2.62, Math.Min(.6, half - .24), false);
                Bay(stone, gold, dark, m, half, BeltTop, DrumHigh, 7.75, 11.9, Math.Min(.62, half - (rib ? .34 : .24)), i % 2 == 0);
            }
            // the string courses under and over the arches, all the way round
            foreach (var y in new[] { -.86, 7.4 }) Course(stone, gold, y, new[] { -.03, 0, .04, .015, .055, .06, .055, .1, .11, .15, .11, .21, .06, .25, -.03, .26 }, .125);
            foreach (var y in new[] { 3.62, 12.98 }) Course(stone, gold, y, new[] { -.03, 0, .05, .02, .05, .07, .09, .11, .12, .17, .12, .23, .04, .27, -.03, .28 }, .2);
            return s.Parts;
        }

        // A moulding round the drum at y, with a gilt bead `bead` over its foot.
        static void Course(Part stone, Part gold, double y, double[] line, double bead)
        {
            var hub = new V3(StairHallEasyRules.HubX, y, StairHallEasyRules.HubZ);
            var ring = new double[line.Length];
            for (int i = 0; i < line.Length; i += 2) { ring[i] = DrumRadius + line[i]; ring[i + 1] = line[i + 1]; }
            HallMason.Lathe(stone, hub, ring, 72);
            HallMason.Ring(gold, hub + Up * bead, HallMason.X, Up, HallMason.Z, DrumRadius + .1, .028, 72, 4);
        }

        // A place on the drum: x metres along it from the bay's middle, d metres out of its face.
        static V3 OnDrum(double m, double x, double y, double d) => Polar(m + x / DrumRadius * 180 / Math.PI, DrumRadius + d, y);
        static V3 OutOf(double m, double x) => Out(m + x / DrumRadius * 180 / Math.PI);
        static V3 AlongIt(double m, double x) => On(m + x / DrumRadius * 180 / Math.PI);

        // One bay from y0 to y1: a panel, a blind arch from `sill` to `spring` and `r` over it, a roundel in the frieze.
        static void Bay(Part stone, Part gold, Part dark, double m, double half, double y0, double y1, double sill, double spring, double r, bool crowned)
        {
            const double deep = .24;
            int n = crowned || y0 > 0 ? 14 : 12;
            Func<int, double> X = k => -r * Math.Cos(Math.PI * k / n), Y = k => spring + r * Math.Sin(Math.PI * k / n);
            Func<double, double, double, V3> P = (x, y, d) => OnDrum(m, x, y, d);
            // the wall round the arch's hole
            Action<double, double, double, double> Wall = (xa, xb, ya, yb) =>
            {
                int k = Math.Max(1, (int)Math.Ceiling((xb - xa) / .5));
                for (int i = 0; i < k; i++)
                {
                    double a = xa + (xb - xa) * i / k, b = xa + (xb - xa) * (i + 1) / k;
                    Curved(stone, P(a, ya, 0), P(b, ya, 0), P(b, yb, 0), P(a, yb, 0), OutOf(m, a), OutOf(m, b));
                }
            };
            Wall(-half, -r, y0, y1);
            Wall(r, half, y0, y1);
            Wall(-r, r, y0, sill);
            for (int k = 0; k < n; k++)
                Curved(stone, P(X(k), Y(k), 0), P(X(k + 1), Y(k + 1), 0), P(X(k + 1), y1, 0), P(X(k), y1, 0), OutOf(m, X(k)), OutOf(m, X(k + 1)));
            // its field, and the reveal round it
            for (int k = 0; k < n; k++)
                Curved(dark, P(X(k), sill, -deep), P(X(k + 1), sill, -deep), P(X(k + 1), Y(k + 1), -deep), P(X(k), Y(k), -deep), OutOf(m, X(k)), OutOf(m, X(k + 1)));
            for (int e = -1; e <= 1; e += 2) stone.Quad(P(e * r, sill, 0), P(e * r, sill, -deep), P(e * r, spring, -deep), P(e * r, spring, 0), AlongIt(m, 0) * -e);
            stone.Quad(P(-r, sill, 0), P(r, sill, 0), P(r, sill, -deep), P(-r, sill, -deep), Up);
            var vault = new V3[n + 1, 2];
            for (int k = 0; k <= n; k++) { vault[k, 0] = P(X(k), Y(k), 0); vault[k, 1] = P(X(k), Y(k), -deep); }
            var centre = P(0, spring, 0);
            stone.Sheet(vault, q => centre - q);
            // the moulding round the arch, a gilt bead inside it and a gilt line on the field
            var ring = new List<Frame> { new Frame(P(-r, sill, 0), OutOf(m, -r), AlongIt(m, -r) * -1) };
            var line = new List<Frame> { new Frame(P(-r + .1, sill + .1, -deep), OutOf(m, -r), AlongIt(m, -r)) };
            for (int k = 0; k <= n; k++)
            {
                double a = Math.PI * k / n;
                V3 away = AlongIt(m, X(k)) * -Math.Cos(a) + Up * Math.Sin(a);
                ring.Add(new Frame(P(X(k), Y(k), 0), OutOf(m, X(k)), away));
                line.Add(new Frame(P(-(r - .1) * Math.Cos(a), spring + (r - .1) * Math.Sin(a), -deep), OutOf(m, X(k)), away * -1));
            }
            ring.Add(new Frame(P(r, sill, 0), OutOf(m, r), AlongIt(m, r)));
            line.Add(new Frame(P(r - .1, sill + .1, -deep), OutOf(m, r), AlongIt(m, r) * -1));
            HallMason.Sweep(stone, ring, new[] { -.02, 0, .045, 0, .055, .035, .055, .1, .03, .135, -.01, .15 });
            HallMason.Sweep(gold, ring, new[] { .045, .008, .075, .012, .075, .042, .05, .048 }, false, 60);
            HallMason.Sweep(gold, line, new[] { 0, 0, .022, .004, .022, .04, 0, .044 }, false, 60);
            Raised(gold, m, -r + .1, r - .1, sill + .1, sill + .144, -deep, -deep + .022);
            Keystone(stone, gold, P(0, spring + r, 0), OutOf(m, 0), AlongIt(m, 0), .1, .15, .33);
            // the panel under it
            double low = y0 + (y0 < 0 ? .22 : .3), high = sill - .62, wide = half - .3;
            Framed(stone, m, -wide, wide, low, high, .07, .05);
            Framed(gold, m, -wide + .1, wide - .1, low + .1, high - .1, .028, .025);
            // and the frieze over it
            double mid = (spring + r + .75 + y1) * .5 + .02;
            V3 o = OutOf(m, 0), u = AlongIt(m, 0);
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

        // A face of the drum between two places on it, turned with it.
        static void Curved(Part p, V3 a, V3 b, V3 c, V3 d, V3 na, V3 nb)
        {
            int i = p.Point(a, na), j = p.Point(b, nb), k = p.Point(c, nb), l = p.Point(d, na);
            p.Tri(i, j, k);
            p.Tri(i, k, l);
        }

        // A slab on the drum's face, x0..x1 along it and y0..y1 up, from d0 out to d1.
        static void Raised(Part p, double m, double x0, double x1, double y0, double y1, double d0, double d1)
        {
            int n = Math.Max(1, (int)Math.Ceiling((x1 - x0) / .45));
            for (int i = 0; i < n; i++)
            {
                double a = x0 + (x1 - x0) * i / n, b = x0 + (x1 - x0) * (i + 1) / n;
                V3 na = OutOf(m, a), nb = OutOf(m, b);
                Curved(p, OnDrum(m, a, y0, d1), OnDrum(m, b, y0, d1), OnDrum(m, b, y1, d1), OnDrum(m, a, y1, d1), na, nb);
                p.Quad(OnDrum(m, a, y0, d0), OnDrum(m, b, y0, d0), OnDrum(m, b, y0, d1), OnDrum(m, a, y0, d1), Down);
                p.Quad(OnDrum(m, a, y1, d0), OnDrum(m, b, y1, d0), OnDrum(m, b, y1, d1), OnDrum(m, a, y1, d1), Up);
            }
            p.Quad(OnDrum(m, x0, y0, d0), OnDrum(m, x0, y1, d0), OnDrum(m, x0, y1, d1), OnDrum(m, x0, y0, d1), AlongIt(m, x0) * -1);
            p.Quad(OnDrum(m, x1, y0, d0), OnDrum(m, x1, y1, d0), OnDrum(m, x1, y1, d1), OnDrum(m, x1, y0, d1), AlongIt(m, x1));
        }

        // A flat frame on it, `w` broad.
        static void Framed(Part p, double m, double x0, double x1, double y0, double y1, double w, double d)
        {
            Raised(p, m, x0, x1, y0, y0 + w, 0, d);
            Raised(p, m, x0, x1, y1 - w, y1, 0, d);
            Raised(p, m, x0, x0 + w, y0 + w, y1 - w, 0, d);
            Raised(p, m, x1 - w, x1, y0 + w, y1 - w, 0, d);
        }

        // ------------------------------------------------------------------ the still picture

        // Everything of the reception that never moves, for the hall's still picture: ArtSource/PawnRush/GrandStairHall/regalia
        // bakes the hall's light into it (Resources/PawnRushGrandStairHall/Look3/Hall3_Regalia.cfhall) and the game shows that
        // instead of the same parts (GrandStairHallPicture.Receive). What moves, swings, burns or breaks stays the game's: ropes
        // and their posts, the floating stones' columns, the bridge's chains, crystals, candles and panes.
        // By the piece of the picture each part goes into: the balustrade fine and plain (from afar, as the game's own), what
        // lies in the floors, what stands round the hub, the bridge.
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
            Add("crystal", Bridge());
            return all;
        }

        // The same by name, for what the game has laid: what the picture holds, what of that throws a shadow worth having (the
        // picture throws none), and what covers holes and bare walls the older hall alone has.
        static readonly string[] Pictured =
        {
            "Landing parapet", "Landing flowers", "Landing inlay", "Dais inlay", "Hall arcade", "Hall bridge", "Hall fans", "Hall drum", "Hall cornice",
            "Pad column collars", "Drum ", "Crystal bridge gilding", "Crystal bridge lanterns",
        };
        static readonly string[] Shading =
        {
            "Landing parapet", "Landing flowers shade", "Hall arcade", "Hall bridge", "Hall fans", "Hall drum ribs", "Hall cornices", "Pad column collars", "Crystal bridge gilding",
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

using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The two stairs after the font (물 층계, R1186 v8, 12-25: clear water where v6 and v7 had wax, and one on either side; what it does and
    // why: RoyalChapelRules.Stair, who moves the water: ChapelWave). What a pawn walks on is wedges on the slope, never drawn; what one
    // sees is steps whose noses lie on it. Towards the pool a balustrade nobody gets over. On the stair five giant scallops on edge, each
    // a small object of its own (the follow camera's round window then takes it out of the way whole), and in the lee of each the dry place
    // laid in white marble with a gold edge: white is dry, blue is wet. At the foot the gilded grating the water runs off by. Over the head
    // the great stone jar in its yoke, the spout that fills it, the water that falls from it.
    //   The west stair is the east one's mirror image in the font's middle line: its colliders are made from mirrored plans (Handed), its
    //   pictures are the east one's in a root turned over (Mirrored).
    public static partial class RoyalChapelBuilder
    {
        const int StairSteps = 52, GrateSteps = 2, ScallopRibs = 14;
        // The sill at a shell's back: its middle so far up the stair from the shell, square to it, and so thick.
        public const float SillAt = .17f, SillThick = .26f;

        // A point `s` metres up the east stair, r out from the font's middle, `up` over its slope.
        static Vector3 OnStair(double s, double r, float up)
        {
            double a = RC.StairAngle(s);
            var p = P(a, r);
            return V(p.x, F(RC.StairY(a)) + up, p.y);
        }

        static void WaterStair(CourseBuilder b, ChapelRound round, float foot, int hand)
        {
            // Wedges narrow enough that the fold in each one's top stays within two fingers of the slope, with a seam in the court's corner.
            var cut = new List<double>();
            void Cut(double a0, double a1, int n) { for (int i = 0; i < n; i++) cut.Add(a0 + (a1 - a0) * i / n); }
            Cut(RC.StairA0, 67.5, 5);
            Cut(67.5, RC.StairA1, 13);
            cut.Add(RC.StairA1);
            for (int i = 0; i + 1 < cut.Count; i++)
            {
                float h0 = F(RC.StairY(cut[i])), h1 = F(RC.StairY(cut[i + 1]));
                Prism(b, Names.Stair(hand), Handed(hand, P(cut[i], RC.StairIn), P(cut[i], RC.WallAt(cut[i])), P(cut[i + 1], RC.WallAt(cut[i + 1])), P(cut[i + 1], RC.StairIn)),
                      foot, true, h0, h0, h1, h1).GetComponent<MeshRenderer>().enabled = false;
            }
            var m = new ChapelMason(Mirrored(b, "RC dress stair " + Hand(hand), hand), "RC dress stair " + Hand(hand));
            Steps(m);
            Grating(m);
            StairRail(b, m, hand);
            for (int k = 0; k < RC.ScallopCount; k++)
            {
                Lee(m, k);
                Scallop(b, hand, k);
            }
            m.Raise();
            Jar(b, round, hand);
        }

        // ------------------------------------------------------------------ the steps, the grating, the balustrade

        // Steps whose noses lie on the slope a pawn walks up, a gold line on each: royal blue, against which one sees the water and its foam.
        static void Steps(ChapelMason m)
        {
            for (int i = GrateSteps - 1; i < StairSteps; i++)
            {
                double a0 = RC.StairAngle(RC.StairLong * i / StairSteps), a1 = RC.StairAngle(RC.StairLong * (i + 1) / StairSteps), w0 = RC.WallAt(a0) + .12, w1 = RC.WallAt(a1) + .12;
                float y = F(RC.StairY(a0)), up = F(RC.StairY(a1));
                Vector2 in0 = P(a0, RC.StairIn), out0 = P(a0, w0), in1 = P(a1, RC.StairIn), out1 = P(a1, w1);
                if (i >= GrateSteps) m.Face(ChapelLook.Blue, OnPlan(in1, y), OnPlan(out1, y), OnPlan(out0, y), OnPlan(in0, y));
                if (i == StairSteps - 1) continue;      // the terrace's own side
                m.Face(ChapelLook.Blue, OnPlan(in1, y - .1f), OnPlan(in1, up), OnPlan(out1, up), OnPlan(out1, y - .1f));
                double mid = (RC.StairIn + w1) / 2;
                m.Box(ChapelLook.Gold, OnPlan(P(a1, mid), up - .018f), V(.05f, .05f, F(w1 - RC.StairIn)), Quaternion.Euler(0f, F(a1), 0f));
            }
        }

        // The grating the water runs off by: gold bars over a dark drain, at the stair's foot.
        static void Grating(ChapelMason m)
        {
            double s0 = .05, s1 = RC.StairLong * GrateSteps / StairSteps - .03;
            Vector3 On(double s, double u, float up) => OnStair(s, RC.StairIn + .03 + (RC.WallAt(RC.StairAngle(s)) - RC.StairIn - .06) * u, up);
            const int across = 6, bars = 8;
            const double under = .08;
            for (int i = 0; i < across; i++)
                m.Face(ChapelLook.Pit, On(s1 + under, i / (double)across, -.05f), On(s1 + under, (i + 1) / (double)across, -.05f), On(s0 - under, (i + 1) / (double)across, -.05f), On(s0 - under, i / (double)across, -.05f));
            for (int k = 0; k <= bars; k++)
            {
                double s = s0 + (s1 - s0) * k / bars;
                m.Rod(ChapelLook.Gold, On(s, 0, -.012f), On(s, 1, -.012f), k == 0 || k == bars ? .035f : .02f, 6);
            }
            for (int i = 0; i <= across; i++) m.Rod(ChapelLook.Gold, On(s0, i / (double)across, -.01f), On(s1, i / (double)across, -.01f), .03f, 6);
        }

        // On the rim's ledge along the stair: a low wall that rises with it, balusters, a rail. What stops a pawn is seen by nobody, the
        // camera neither, and leans down towards the stair, so that nobody comes to stand on it. Where the rim itself is a rail's height
        // over the steps it does without.
        static void StairRail(CourseBuilder b, ChapelMason m, int hand)
        {
            float rim = F(RC.RimY), tall = F(RC.RailTall), top = tall - .12f;
            double water = RC.StairIn - RC.RailThick, mid = RC.StairIn - RC.RailThick / 2, from = RC.StairLong * (RC.RimY - RC.RailTall - RC.LandingY) / (RC.LoftY - RC.LandingY), open = from + 1.7;
            const int pieces = 10;
            for (int i = 0; i < pieces; i++)
            {
                double a0 = RC.StairAngle(from + (RC.StairLong - from) * i / pieces), a1 = RC.StairAngle(from + (RC.StairLong - from) * (i + 1) / pieces);
                float h0 = F(RC.StairY(a0)) + tall, h1 = F(RC.StairY(a1)) + tall;
                Unseen(Prism(b, Names.StairRail(hand), Handed(hand, P(a0, water), P(a0, RC.StairIn), P(a1, RC.StairIn), P(a1, water)), rim - .3f, false, h0 + .25f, h0, h1, h1 + .25f));
            }
            // The wall: as high as the rail where there is no room for balusters yet.
            const int bays = 36;
            var rail = new List<Vector3>();
            var line = new List<Vector3>();
            for (int i = 0; i <= bays; i++)
            {
                double s = from + (RC.StairLong - from) * i / bays;
                rail.Add(OnStair(s, mid, top + .04f));
                line.Add(OnStair(s, mid, top + .15f));
                if (i == bays) break;
                double next = from + (RC.StairLong - from) * (i + 1) / bays;
                bool shut = (s + next) / 2 < open;
                float up = shut ? top : .17f;
                Vector3 On(double at, double r, float y) => OnStair(at, r, y);
                Vector3 Foot(double at, double r) { var p = OnStair(at, r, 0f); p.y = rim - .05f; return p; }
                m.Face(ChapelLook.Marble, Foot(next, water), On(next, water, up), On(s, water, up), Foot(s, water));
                m.Face(ChapelLook.Marble, On(s, RC.StairIn, -.2f), On(s, RC.StairIn, up), On(next, RC.StairIn, up), On(next, RC.StairIn, -.2f));
                m.Face(ChapelLook.Marble, On(next, water, up), On(next, RC.StairIn, up), On(s, RC.StairIn, up), On(s, water, up));
                if (!shut)
                {
                    float under = Mathf.Max(.17f, rim - OnStair(s, mid, 0f).y), high = top - under;
                    if (high > .3f)
                        m.Lathe(ChapelLook.Marble, OnStair(s, mid, under), Vector3.up, 10, new Vector2(.085f, 0f), new Vector2(.085f, .07f * high), new Vector2(.045f, .12f * high), new Vector2(.08f, .36f * high),
                                new Vector2(.04f, .68f * high), new Vector2(.055f, .86f * high), new Vector2(.085f, .92f * high), new Vector2(.085f, high));
                }
            }
            m.Tube(ChapelLook.Marble, rail, .11f, 8);
            m.Tube(ChapelLook.Gold, line, .035f);
            // Royal blue panels in the wall towards the pool, where it is tall enough to be seen over the rim, a gilded star in each.
            const int panel = 3;                    // bays to one
            for (int i = 0; i + panel <= bays; i += panel)
            {
                double p0 = from + (RC.StairLong - from) * i / bays + .1, p1 = from + (RC.StairLong - from) * (i + panel) / bays - .1;
                float low = rim + .2f;
                Vector3 On(double at, float y) { var p = OnStair(at, water - .012, 0f); p.y = y; return p; }
                float Top(double at) => OnStair(at, mid, -.18f).y;
                if (Top(p0) - low < .5f) continue;
                var frame = new List<Vector3> { On(p0, low) };
                for (int k = 0; k < panel; k++)
                {
                    double q0 = p0 + (p1 - p0) * k / panel, q1 = p0 + (p1 - p0) * (k + 1) / panel;
                    m.Face(ChapelLook.Blue, On(q1, low), On(q1, Top(q1)), On(q0, Top(q0)), On(q0, low));
                    frame.Add(On(q0, Top(q0)));
                }
                frame.Add(On(p1, Top(p1)));
                frame.Add(On(p1, low));
                m.Tube(ChapelLook.Gold, frame, .022f, 5, true);
                double amid = (p0 + p1) / 2, a = RC.StairAngle(amid);
                float tallest = Top(amid) - low;
                var inward = V(-F(RC.Sin(a)), 0f, -F(RC.Cos(a)));
                Star(m, On(amid, low + tallest * .5f) + inward * .03f, RightOf(inward), inward, Mathf.Min(.34f, tallest * .3f));
            }
            // Posts at its two ends, a gilded ball on each.
            foreach (double s in new[] { from + .1, RC.StairLong - .18 })
            {
                var at = OnStair(s, mid, 0f);
                float high = at.y + tall + .22f;
                m.Box(ChapelLook.Marble, V(at.x, (rim - .05f + high) * .5f, at.z), V(.42f, high - rim + .05f, .42f), Quaternion.Euler(0f, F(RC.StairAngle(s)), 0f));
                m.Box(ChapelLook.Marble, V(at.x, high + .04f, at.z), V(.54f, .1f, .54f), Quaternion.Euler(0f, F(RC.StairAngle(s)), 0f));
                m.Ball(ChapelLook.Gold, V(at.x, high + .25f, at.z), .19f);
            }
        }

        // ------------------------------------------------------------------ the scallops

        // The dry place behind shell k, laid in white marble on the blue steps: whoever's hips are over it stands dry.
        static void Lee(ChapelMason m, int k)
        {
            Vector3 On(double c, double d, float up)
            {
                RC.FromScallop(k, c, d, out double s, out double r);
                return OnStair(s, r, up);
            }
            double Back(double c) => RC.ScallopCup(c) + .03;
            double Edge(double c) => RC.LeeFrom + (RC.LeeTo - RC.LeeFrom) * System.Math.Pow(System.Math.Max(0, (RC.ScallopHalf - c) / (2 * RC.ScallopHalf)), .8);
            const int n = 22;
            double c0 = -RC.ScallopHalf - .03, c1 = .88;
            var edge = new List<Vector3>();
            for (int i = 0; i <= n; i++) edge.Add(On(c0 + (c1 - c0) * i / n, Back(c0 + (c1 - c0) * i / n), .035f));
            for (int i = n; i >= 0; i--) edge.Add(On(c0 + (c1 - c0) * i / n, System.Math.Max(Back(c0 + (c1 - c0) * i / n), Edge(c0 + (c1 - c0) * i / n)), .035f));
            for (int i = 0; i < n; i++)
            {
                double a = c0 + (c1 - c0) * i / n, z = c0 + (c1 - c0) * (i + 1) / n;
                Flat(m, ChapelLook.Marble, On(a, Back(a), .03f), On(z, Back(z), .03f), On(z, System.Math.Max(Back(z), Edge(z)), .03f), On(a, System.Math.Max(Back(a), Edge(a)), .03f));
                // Its lower side, down onto the steps.
                Vector3 p = On(a, System.Math.Max(Back(a), Edge(a)), .03f), q = On(z, System.Math.Max(Back(z), Edge(z)), .03f), low = Vector3.down * .16f;
                bool turned = Vector3.Dot(Vector3.Cross(Vector3.up, q - p), On(0, 2, 0f) - On(0, 0, 0f)) < 0f;
                if (turned) m.Face(ChapelLook.Marble, q + low, q, p, p + low);
                else m.Face(ChapelLook.Marble, p + low, p, q, q + low);
            }
            m.Tube(ChapelLook.Gold, edge, .028f, 6, true);
            // A gilded star to stand on.
            var star = new List<Vector2>();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f, far = i % 2 == 0 ? .24f : .11f;
                star.Add(new Vector2(-.12f + far * Mathf.Sin(a), .08f + far * Mathf.Cos(a)));
            }
            for (int i = 0; i < 16; i++) Flat(m, ChapelLook.Gold, On(-.12, .08, .036f), On(star[i].x, star[i].y, .036f), On(star[(i + 1) % 16].x, star[(i + 1) % 16].y, .036f));
        }

        // A face lying on the slope, seen from above whichever way its corners run.
        static void Flat(ChapelMason m, Material material, params Vector3[] c)
        {
            if (Vector3.Cross(c[1] - c[0], c[2] - c[0]).y < 0f) System.Array.Reverse(c);
            m.Face(material, c);
        }

        // Shell k in a frame of its own: x to the font's middle (on the west stair away from it), z down the stair, y up from the slope at its place.
        static void Scallop(CourseBuilder b, int hand, int k)
        {
            double at = RC.ScallopS(k), r = RC.ScallopR(k), a = RC.StairAngle(at);
            var place = Handed(P(a, r), hand);
            var root = Root(b, Names.Scallop(hand, k), V(place.x, OnStair(at, r, 0f).y, place.y), hand == 0 ? F(a) + 90f : -F(a) - 90f);
            var own = new CourseBuilder(b.kit, root);
            float side = RC.ScallopByWall(k) ? 1f : -1f, steep = Mathf.Tan(F(RC.StairSlopeDegrees(r)) * Mathf.Deg2Rad), half = F(RC.ScallopHalf), thick = F(RC.ScallopThick) * .5f, tall = F(RC.ScallopTall);
            // Its solid: five uprights along its cup, unseen, the outer ones as much lower as its rim is there.
            const int uprights = 5;
            Vector2 Along(float c, float off)
            {
                // The way across the cup's line at c.
                float lean = F(RC.ScallopCup(c + .01) - RC.ScallopCup(c - .01)) / .02f;
                var out1 = new Vector2(-lean, 1f).normalized;
                return new Vector2(side * (c + out1.x * off), F(RC.ScallopCup(c)) + out1.y * off);
            }
            for (int i = 0; i < uprights; i++)
            {
                float c0 = Mathf.Lerp(-half, half, i / (float)uprights), c1 = Mathf.Lerp(-half, half, (i + 1f) / uprights), out1 = Mathf.Abs(i - uprights / 2) / (uprights * .5f);
                float y = -steep * F(RC.ScallopCup((c0 + c1) * .5f)), top = y + tall * (out1 < .3f ? 1f : out1 < .7f ? .97f : .82f);
                Prism(own, Names.Scallop(hand, k) + " solid", Handed(hand, Along(c0, -thick), Along(c0, thick), Along(c1, thick), Along(c1, -thick)), y - .5f, false, top).GetComponent<MeshRenderer>().enabled = false;
            }
            // Its picture: ribs from the hinge to a scalloped rim, white and rose, seen from both sides; a gilded edge and hinge.
            Vector3 Spot(float f, float u, float back)
            {
                float turn = f * 158f * Mathf.Deg2Rad, rib = Mathf.Cos(Mathf.PI * ScallopRibs * f), big = 1f + .02f * rib;
                float Round(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), .8f);
                float c = half * Round(Mathf.Sin(turn)) * big * u, up = Mathf.Lerp(.05f, .98f + (tall - .96f) * Round(Mathf.Cos(turn)) * big, u);
                float lean = Mathf.Max(0f, up - .9f), d = F(RC.ScallopCup(c)) + .28f * lean * lean + .035f * rib * Mathf.Min(1f, u * 1.6f) - back;
                return V(side * c, up - steep * F(RC.ScallopCup(c)), d);
            }
            var m = new ChapelMason(Mirrored(own, Names.Scallop(hand, k) + " picture", hand), Names.Scallop(hand, k) + " look");
            for (int rib = -ScallopRibs; rib <= ScallopRibs; rib++)
            {
                float f0 = Mathf.Max(-1f, (rib - .5f) / ScallopRibs), f1 = Mathf.Min(1f, (rib + .5f) / ScallopRibs);
                var wears = rib % 2 == 0 ? ChapelLook.Scallop : ChapelLook.ScallopRose;
                foreach (float back in new[] { 0f, .07f })
                {
                    float off = back;
                    m.Sheet(wears, 4, 8, (u, v) =>
                    {
                        const float e = .004f;
                        float f = Mathf.Lerp(f0, f1, u), far = Mathf.Lerp(.02f, 1f, v), near = Mathf.Max(.08f, far);
                        var n = Vector3.Cross(Spot(f + e, near, off) - Spot(f - e, near, off), Spot(f, near + e, off) - Spot(f, near - e, off)).normalized;
                        if (n.z < 0f == (off == 0f)) n = -n;
                        var p = Spot(f, far, off);
                        return (p, n, new Vector2(p.x, p.y));
                    });
                }
            }
            var edge = new List<Vector3>();
            for (int i = 0; i <= 112; i++) edge.Add(Spot(i / 56f - 1f, 1f, .035f));
            m.Tube(ChapelLook.Gold, edge, .042f);
            float hinge = -steep * F(RC.ScallopCup(0));
            m.Ball(ChapelLook.Gold, V(0f, hinge + .13f, F(RC.ScallopCup(0)) + .05f), .15f);
            foreach (int s in new[] { -1, 1 })
                m.Box(ChapelLook.Gold, V(s * .25f, hinge + .15f, F(RC.ScallopCup(.25)) + .03f), V(.34f, .17f, .1f), Quaternion.Euler(0f, -s * 14f, s * 10f));
            // At its back a sill of marble, on which the waves break.
            const int sill = 9;
            for (int i = 0; i < sill; i++)
            {
                float c = Mathf.Lerp(-half, half, (i + .5f) / sill), e = half / sill;
                Vector2 p = Along(c - e, -SillAt), q = Along(c + e, -SillAt), mid = (p + q) * .5f, way = q - p;
                float y = -steep * mid.y;
                m.Box(ChapelLook.Marble, V(mid.x, y + .1f, mid.y), V(SillThick, .62f, way.magnitude + .05f), Quaternion.Euler(0f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f));
            }
            m.Raise();
        }

        // ------------------------------------------------------------------ the jar

        // How far out from the font's middle, by the wall, the jar's water comes down on the steps.
        const double WaterDown = 20.4;

        // The jar over the head of the stair: marble with gilded hoops, hung by its two trunnions in a yoke out of the corner, over it a
        // spout; and the wave it pours (ChapelWave, whose frame is the east stair's).
        static void Jar(CourseBuilder b, ChapelRound round, int hand)
        {
            var at = P(RC.JarA, RC.JarR);
            float wide = F(RC.JarWide), foot = F(RC.JarFoot - RC.JarAxis), top = F(RC.JarTop - RC.JarAxis), axis = F(RC.JarAxis);
            // Solid so that the camera goes round it; nobody gets up to it.
            var stands = Handed(at, hand);
            YardKit.Cylinder(b.parent, Names.Jar(hand) + " solid", V(stands.x, axis + (foot + top) * .5f, stands.y), Vector3.up, 2f * wide + .1f, top - foot, Grey, Solid.NoClimb).GetComponent<MeshRenderer>().enabled = false;
            var root = Mirrored(b, Names.Wave(hand), hand);
            Vector3 pivot = V(at.x, axis, at.y), lands = OnStair(RC.WaveS0, WaterDown, .05f), way = lands - pivot;
            var turn = Quaternion.Euler(0f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f);
            Material gold = ChapelLook.Gold, marble = ChapelLook.Marble;
            // The yoke: from each trunnion a gilded arm out to the wall, a marble corbel at its end.
            var yoke = new ChapelMason(root, "RC jar yoke " + Hand(hand));
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 end = pivot + turn * V(s * (wide + .24f), 0f, 0f);
                RC.FontPolar(end.x, end.z, out double a, out double r);
                var wall = P(a, RC.WallAt(a));
                var to = V(wall.x, axis, wall.y);
                var outward = V(F(RC.Sin(a)), 0f, F(RC.Cos(a)));
                yoke.Ball(gold, end, .19f);
                yoke.Rod(gold, pivot + turn * V(s * (wide - .1f), 0f, 0f), end, .085f);
                if (r > RC.WallAt(a) - .1) continue;
                yoke.Rod(gold, end, to, .085f);
                yoke.Rod(gold, V(end.x, axis, end.z) + outward * .15f, to + Vector3.down * 1.15f, .055f);
                yoke.Lathe(marble, to + outward * .02f, -outward, 16, new Vector2(.42f, 0f), new Vector2(.42f, .1f), new Vector2(.42f, .1f), new Vector2(.24f, .24f), new Vector2(0f, .26f));
            }
            // The spout that fills it: a gilded shell under the cornice, in the corner behind.
            var corner = P(RC.JarA, RC.WallAt(RC.JarA) - .05);
            Vector3 mouth = V(at.x, CorniceY - .75f, at.y), back = V(corner.x, CorniceY - .6f, corner.y);
            yoke.Rod(gold, back, mouth, .13f, 10);
            yoke.Ball(gold, mouth, .17f);
            yoke.Lathe(marble, back, (mouth - back).normalized, 16, new Vector2(.5f, 0f), new Vector2(.5f, .12f), new Vector2(.5f, .12f), new Vector2(.2f, .3f), new Vector2(0f, .32f));
            yoke.Raise();
            // The jar, about its axis.
            var jar = Root(new CourseBuilder(b.kit, root), Names.Jar(hand), pivot);
            jar.localRotation = turn;
            var m = new ChapelMason(jar, Names.Jar(hand) + " look");
            float rim = wide * .86f;
            m.Lathe(marble, Vector3.zero, Vector3.up, 32, new Vector2(0f, foot), new Vector2(wide * .46f, foot), new Vector2(wide * .46f, foot), new Vector2(wide * .5f, foot + .1f), new Vector2(wide * .34f, foot + .24f), new Vector2(wide * .36f, foot + .32f),
                    new Vector2(wide * .70f, foot + .62f), new Vector2(wide * .94f, foot + 1.02f), new Vector2(wide, foot + 1.36f), new Vector2(wide * .93f, foot + 1.72f), new Vector2(wide * .74f, foot + 1.98f), new Vector2(wide * .66f, foot + 2.14f),
                    new Vector2(wide * .72f, top - .24f), new Vector2(rim, top), new Vector2(rim, top), new Vector2(rim - .09f, top), new Vector2(rim - .09f, top), new Vector2(wide * .60f, top - .28f), new Vector2(wide * .54f, foot + 2.12f),
                    new Vector2(wide * .60f, foot + 1.9f), new Vector2(wide * .80f, foot + 1.4f), new Vector2(0f, foot + .5f));
            Hoop(m, gold, V(0f, top, 0f), rim - .03f, .065f, 36);
            Hoop(m, gold, V(0f, foot + 1.36f, 0f), wide + .01f, .05f, 36);
            Hoop(m, gold, V(0f, foot + 1.98f, 0f), wide * .755f, .04f, 32);
            Hoop(m, gold, V(0f, foot + .28f, 0f), wide * .36f, .055f, 24);
            for (int k = 0; k < 8; k++)
            {
                // Fluting on its shoulder, a star on every other of its sides.
                var outward = Quaternion.Euler(0f, 22.5f + 45f * k, 0f) * Vector3.forward;
                if (k % 2 == 0) Star(m, outward * (wide * .985f) + Vector3.up * (foot + 1.02f), RightOf(outward), outward, .26f);
                m.Rod(gold, outward * (wide * .95f) + Vector3.up * (foot + 1.74f), outward * (wide * .97f) + Vector3.up * (foot + 1.42f), .03f, 6);
            }
            foreach (int s in new[] { -1, 1 }) m.Lathe(gold, V(s * (wide - .06f), 0f, 0f), V(s, 0f, 0f), 16, new Vector2(.22f, 0f), new Vector2(.22f, .08f), new Vector2(.22f, .08f), new Vector2(0f, .1f));
            m.Raise();
            var inIt = Root(new CourseBuilder(b.kit, jar), "Cue jar water " + Hand(hand), Vector3.zero);
            var face = new ChapelMason(inIt, "Cue jar water " + Hand(hand));
            face.Lathe(ChapelLook.Pool, Vector3.zero, Vector3.up, 24, new Vector2(wide * .62f, 0f), new Vector2(0f, .02f));
            face.Raise();
            // What fills it, from the spout down into the jar.
            var filling = Root(new CourseBuilder(b.kit, root), "Cue jar spout " + Hand(hand), Vector3.zero);
            var stream = new ChapelMason(filling, "Cue jar spout " + Hand(hand));
            stream.Rod(Foam, mouth, pivot + Vector3.up * (foot + 1.6f), .1f, 10);
            stream.Raise();
            // The wave on the steps and the water falling to them: meshes ChapelWave draws. ("fx": what the camera's round window need not list.)
            MeshFilter Drawn(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                var look = go.AddComponent<MeshRenderer>();
                look.sharedMaterials = new[] { ChapelLook.FloodDepth, ChapelLook.Flood };
                look.enabled = false;
                return go.AddComponent<MeshFilter>();
            }
            root.gameObject.AddComponent<ChapelWave>().Configure(round, hand, Drawn("Cue water wave fx"), Drawn("Cue water fall fx"), jar, inIt, filling, new Vector2(rim, top), lands);
        }
    }
}

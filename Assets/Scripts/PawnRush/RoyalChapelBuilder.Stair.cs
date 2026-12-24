using System.Collections.Generic;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;
using Solid = ChessFight.PawnRush.YardKit.Solid;

namespace ChessFight.PawnRush
{
    // The stair after the font (촛농 물결 층계, R1131 v6, 12-24, "촛농 물결로"; what it does and why: RoyalChapelRules.Stair, who moves
    // the wax: ChapelWave). What a pawn walks on is wedges on the slope, never drawn; what one sees is steps whose noses lie on it.
    // Towards the pool a balustrade nobody gets over. On the stair five giant scallops on edge, each a small object of its own (the
    // follow camera's round window then takes it out of the way whole), and in the lee of each the dry place laid in blue with a gold
    // edge: blue is dry, orange is hot. At the foot the gilded grating the wax runs off by. Over the head, on a console out of the
    // wall, the great candle: its flame, its brim, the wax that falls from it.
    public static partial class RoyalChapelBuilder
    {
        const int StairSteps = 52, GrateSteps = 2, ScallopRibs = 14;
        // The sill at a shell's back: its middle so far up the stair from the shell, square to it, and so thick.
        public const float SillAt = .17f, SillThick = .26f;

        // A point `s` metres up the stair, r out from the font's middle, `up` over its slope.
        static Vector3 OnStair(double s, double r, float up)
        {
            double a = RC.StairAngle(s);
            var p = P(a, r);
            return V(p.x, F(RC.StairY(a)) + up, p.y);
        }

        static void WaxStair(CourseBuilder b, ChapelRound round, float foot)
        {
            // Wedges narrow enough that the fold in each one's top stays within two fingers of the slope, with seams in the room's corners.
            var cut = new List<double>();
            void Cut(double a0, double a1, int n) { for (int i = 0; i < n; i++) cut.Add(a0 + (a1 - a0) * i / n); }
            Cut(RC.StairA0, 67.5, 5);
            Cut(67.5, 22.5, 12);
            Cut(22.5, RC.StairA1, 4);
            cut.Add(RC.StairA1);
            for (int i = 0; i + 1 < cut.Count; i++)
            {
                float h0 = F(RC.StairY(cut[i])), h1 = F(RC.StairY(cut[i + 1]));
                Prism(b, Names.Stair, new[] { P(cut[i], RC.StairIn), P(cut[i], RC.WallAt(cut[i])), P(cut[i + 1], RC.WallAt(cut[i + 1])), P(cut[i + 1], RC.StairIn) },
                      foot, true, h0, h0, h1, h1).GetComponent<MeshRenderer>().enabled = false;
            }
            var m = new ChapelMason(b.parent, "RC dress stair");
            Steps(m);
            Grating(m);
            StairRail(b, m);
            for (int k = 0; k < RC.ScallopCount; k++)
            {
                Lee(m, k);
                Scallop(b, k);
            }
            m.Raise();
            Candle(b, round);
        }

        // ------------------------------------------------------------------ the steps, the grating, the balustrade

        // Steps whose noses lie on the slope a pawn walks up, a gold line on each.
        static void Steps(ChapelMason m)
        {
            for (int i = GrateSteps - 1; i < StairSteps; i++)
            {
                double a0 = RC.StairAngle(RC.StairLong * i / StairSteps), a1 = RC.StairAngle(RC.StairLong * (i + 1) / StairSteps), w0 = RC.WallAt(a0) + .12, w1 = RC.WallAt(a1) + .12;
                float y = F(RC.StairY(a0)), up = F(RC.StairY(a1));
                Vector2 in0 = P(a0, RC.StairIn), out0 = P(a0, w0), in1 = P(a1, RC.StairIn), out1 = P(a1, w1);
                if (i >= GrateSteps) m.Face(ChapelLook.Marble, OnPlan(in1, y), OnPlan(out1, y), OnPlan(out0, y), OnPlan(in0, y));
                if (i == StairSteps - 1) continue;      // the balcony's own side
                m.Face(ChapelLook.Marble, OnPlan(in1, y - .1f), OnPlan(in1, up), OnPlan(out1, up), OnPlan(out1, y - .1f));
                double mid = (RC.StairIn + w1) / 2;
                m.Box(ChapelLook.Gold, OnPlan(P(a1, mid), up - .018f), V(.05f, .05f, F(w1 - RC.StairIn)), Quaternion.Euler(0f, F(a1), 0f));
            }
        }

        // The grating the wax runs off by: gold bars over a dark drain, at the stair's foot.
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
        static void StairRail(CourseBuilder b, ChapelMason m)
        {
            float rim = F(RC.RimY), tall = F(RC.RailTall), top = tall - .12f;
            double water = RC.StairIn - RC.RailThick, mid = RC.StairIn - RC.RailThick / 2, from = RC.StairLong * (RC.RimY - RC.RailTall - RC.LandingY) / (RC.LoftY - RC.LandingY), open = from + 1.7;
            const int pieces = 10;
            for (int i = 0; i < pieces; i++)
            {
                double a0 = RC.StairAngle(from + (RC.StairLong - from) * i / pieces), a1 = RC.StairAngle(from + (RC.StairLong - from) * (i + 1) / pieces);
                float h0 = F(RC.StairY(a0)) + tall, h1 = F(RC.StairY(a1)) + tall;
                Unseen(Prism(b, Names.StairRail, new[] { P(a0, water), P(a0, RC.StairIn), P(a1, RC.StairIn), P(a1, water) }, rim - .3f, false, h0 + .25f, h0, h1, h1 + .25f));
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

        // The dry place behind shell k: whoever's hips are over it stands dry.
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
                Flat(m, ChapelLook.Blue, On(a, Back(a), .03f), On(z, Back(z), .03f), On(z, System.Math.Max(Back(z), Edge(z)), .03f), On(a, System.Math.Max(Back(a), Edge(a)), .03f));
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

        // Shell k in a frame of its own: x to the font's middle, z down the stair, y up from the slope at its place.
        static void Scallop(CourseBuilder b, int k)
        {
            double at = RC.ScallopS(k), r = RC.ScallopR(k), a = RC.StairAngle(at);
            var root = Root(b, Names.Scallop(k), OnStair(at, r, 0f), F(a) + 90f);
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
                Prism(own, Names.Scallop(k) + " solid", new[] { Along(c0, -thick), Along(c0, thick), Along(c1, thick), Along(c1, -thick) }, y - .5f, false, top).GetComponent<MeshRenderer>().enabled = false;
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
            var m = new ChapelMason(root, Names.Scallop(k) + " look");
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
            // At its back a sill of marble, and the wax of all the waves before, gone hard where they broke on it.
            const int sill = 9;
            for (int i = 0; i < sill; i++)
            {
                float c = Mathf.Lerp(-half, half, (i + .5f) / sill), e = half / sill;
                Vector2 p = Along(c - e, -SillAt), q = Along(c + e, -SillAt), mid = (p + q) * .5f, way = q - p;
                float y = -steep * mid.y;
                m.Box(ChapelLook.Marble, V(mid.x, y + .1f, mid.y), V(SillThick, .62f, way.magnitude + .05f), Quaternion.Euler(0f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, 0f));
            }
            m.Sheet(ChapelLook.Candle, 26, 7, (u, v) =>
            {
                Vector3 On(float x, float y)
                {
                    float c = Mathf.Lerp(-half - .02f, half + .02f, x), q = c / half, d = F(RC.ScallopCup(c)) - .06f - (.62f + .08f * Mathf.Sin(c * 13f)) * y;
                    float up = (.98f - .42f * q * q + .06f * Mathf.Sin(c * 11f + 1f)) * Mathf.Pow(1f - y, 1.7f) - .14f * y + .03f * Mathf.Sin(c * 23f) * y * (1f - y) * 4f;
                    return V(side * c, up - steep * d, d);
                }
                const float e = .01f;
                var n = Vector3.Cross(On(u + e, v) - On(u - e, v), On(u, Mathf.Min(1f, v + e)) - On(u, Mathf.Max(0f, v - e)));
                if (n.y < 0f) n = -n;
                return (On(u, v), n, new Vector2(u * 2f, v));
            });
            m.Raise();
        }

        // ------------------------------------------------------------------ the great candle

        // Which side it runs over on, degrees from north: down the stair and a little to the pool, so that the wax comes down on the
        // steps before the uppermost shell, in sight of the landing.
        const float RunsOver = 142f;

        static void Candle(CourseBuilder b, ChapelRound round)
        {
            var axis = P(RC.CandleA, RC.CandleR);
            float r = F(RC.CandleWide), foot = F(RC.CandleFoot), top = F(RC.CandleTop);
            var root = Root(b, Names.Candle, V(axis.x, 0f, axis.y));
            // Solid so that the camera goes round it; nobody gets up to it.
            foreach (var part in new[] { YardKit.Cylinder(root, Names.Candle + " solid", V(0f, (foot + top) * .5f, 0f), Vector3.up, 2f * r + .1f, top - foot, Grey, Solid.NoClimb),
                                         YardKit.Cylinder(root, Names.Candle + " console solid", V(0f, foot - .25f, 0f), Vector3.up, 2.7f, .5f, Grey, Solid.NoClimb) })
                part.GetComponent<MeshRenderer>().enabled = false;
            var m = new ChapelMason(root, Names.Candle + " look");
            Material gold = ChapelLook.Gold, marble = ChapelLook.Marble, wax = ChapelLook.Candle;
            void Ring(float radius, float y, float thick)
            {
                var line = new List<Vector3>();
                for (int i = 0; i < 32; i++) line.Add(V(radius * Mathf.Sin(i * Mathf.PI / 16f), y, radius * Mathf.Cos(i * Mathf.PI / 16f)));
                m.Tube(gold, line, thick, 6, true);
            }
            // The console: three tiers stepping out of the wall, the candle's gilded foot on it.
            foreach (var (far, wide, y0, y1) in new[] { (16.75, .42f, 5.75f, 6.45f), (16.3, .85f, 6.4f, 7.0f), (RC.CandleR + .06, 1.35f, 6.95f, foot) })
            {
                var p = P(RC.CandleA, far) - axis;
                float tall = y1 - y0;
                m.Lathe(marble, V(p.x, y0, p.y), Vector3.up, 24, new Vector2(0f, 0f), new Vector2(wide * .35f, .02f), new Vector2(wide * .72f, tall * .38f), new Vector2(wide * .95f, tall * .7f), new Vector2(wide * .95f, tall * .7f),
                        new Vector2(wide, tall * .72f), new Vector2(wide, tall), new Vector2(wide, tall), new Vector2(0f, tall));
            }
            Ring(1.36f, foot - .09f, .06f);
            m.Lathe(gold, V(0f, foot, 0f), Vector3.up, 28, new Vector2(1.16f, 0f), new Vector2(1.24f, .14f), new Vector2(1.06f, .42f), new Vector2(r + .06f, .5f), new Vector2(r + .06f, .5f), new Vector2(r - .02f, .52f));
            // The candle, a rim of wax standing round its top, runs of wax down its sides, two gold bands, a star.
            m.Lathe(wax, V(0f, foot + .4f, 0f), Vector3.up, 32, new Vector2(r, 0f), new Vector2(r, top - foot - .75f), new Vector2(r * 1.05f, top - foot - .52f), new Vector2(r * 1.06f, top - foot - .40f), new Vector2(r * .93f, top - foot - .42f), new Vector2(r * .8f, top - foot - .56f), new Vector2(0f, top - foot - .56f));
            Ring(r + .02f, foot + .95f, .06f);
            Ring(r + .02f, top - .95f, .06f);
            var random = new System.Random(8);
            for (int i = 0; i < 17; i++)
            {
                float turn = (i + .7f * (float)random.NextDouble()) * 2f * Mathf.PI / 17f, run = .35f + 1.5f * (float)random.NextDouble(), thick = .075f + .05f * (float)random.NextDouble();
                var way = V(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                m.Rod(wax, way * (r + .02f) + Vector3.up * (top - .1f), way * (r + .02f) + Vector3.up * (top - run), thick, 8);
                m.Ball(wax, way * (r + .03f) + Vector3.up * (top - run), thick * 1.25f, 8);
            }
            foreach (float turn in new[] { RunsOver + 75f, RunsOver + 150f, RunsOver - 80f })
            {
                var outward = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
                Star(m, outward * (r + .05f) + Vector3.up * (foot + 2.5f), RightOf(outward), outward, .46f);
            }
            m.Rod(ChapelLook.Pit, V(0f, top - .3f, 0f), V(.03f, top + .5f, 0f), .06f, 8);
            m.Raise();
            // Its flame and its brim, which ChapelWave scales about their feet.
            var flame = Root(b, "Cue great flame", V(axis.x, top + .28f, axis.y));
            var fire = new ChapelMason(flame, "Cue great flame");
            fire.Lathe(ChapelLook.Flame, Vector3.zero, Vector3.up, 18, new Vector2(0f, 0f), new Vector2(.24f, .16f), new Vector2(.38f, .5f), new Vector2(.36f, .85f), new Vector2(.24f, 1.35f), new Vector2(.10f, 1.85f), new Vector2(0f, 2.2f));
            fire.Raise();
            var brim = Root(b, "Cue great brim", V(axis.x, top - .16f, axis.y));
            var hot = new ChapelMason(brim, "Cue great brim");
            hot.Lathe(ChapelLook.HotWax, Vector3.zero, Vector3.up, 28, new Vector2(r * 1.03f, 0f), new Vector2(r * 1.03f, .1f), new Vector2(r * .92f, .24f), new Vector2(r * .6f, .34f), new Vector2(0f, .38f));
            hot.Raise();
            // The wave on the steps and the wax falling to them (as much as a wave WaveTall high looks to need): meshes ChapelWave draws. ("fx": what the camera's round window need not list.)
            var waves = Root(b, Names.Wave, Vector3.zero);
            MeshFilter Drawn(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(waves, false);
                var look = go.AddComponent<MeshRenderer>();
                look.sharedMaterial = ChapelLook.HotWax;
                look.enabled = false;
                return go.AddComponent<MeshFilter>();
            }
            waves.gameObject.AddComponent<ChapelWave>().Configure(round, Drawn("Cue wax wave fx"), Drawn("Cue wax fall fx"), flame, brim, V(axis.x, 0f, axis.y), RunsOver, new[]
            {
                V(r * .55f, top + .06f, 1.1f), V(r * 1.02f, top + .12f, 1.1f), V(r * 1.10f, top - .05f, 1.1f), V(r * 1.12f, top - .8f, 1.05f), V(r * 1.12f, foot + .9f, .98f), V(r * 1.18f, foot + .5f, .96f),
                V(1.40f, foot + .12f, .92f), V(1.47f, foot - .1f, .88f), V(1.52f, foot - .7f, .82f), V(1.62f, foot - 1.9f, .76f), V(1.78f, F(RC.StairY(18)) + .35f, .76f), V(2.05f, F(RC.StairY(19)) + .02f, .80f),
            });
        }
    }
}

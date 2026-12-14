using System;
using System.Collections.Generic;

namespace ChessFight.Network
{
    // R1058 (the user's pick of R1055, 2026-12-12 "이대로 짓기"; R1055 was their words of that day: "대계단의 계단처럼 장애물만
    // 없으면 쉽게 건널 수 있는 구간은 굳이 추가적으로 다리를 놓거나 하지 않아도 돼. 배 다리처럼 장애물이 멈춘다고 해서 쉽게
    // 건너지 못하는 곳들을 위주로 기획하면 돼"): the Grand Stair Hall's easy way where stopping a beat's obstacle is not
    // enough (beats 4, 5 and 8 of Docs/PawnRush/PAWN_RUSH_RELIEF_WAYS_V3_PROPOSAL.md), worked out from numbers alone so
    // the Core tests check it without Unity:
    //
    //   the floating stones  the bobbing ones come to rest at their middle height and a small stone comes up into every
    //                        gap - between two stones, and between the curving stair and the first and the last and the
    //                        north landing - cut to it: its two ends are the facing edges either side (a little past
    //                        them, StoneTuck), its top halfway between theirs. A stone path 2.6 m wide rising 0.094 m a
    //                        step (Facing, Nearest, Between).
    //   the jump pad and     the 02 jump pad sinks level with the north landing and a gold pad like it comes up in the
    //   the dive gaps        middle of dive landings 1 and 2; whoever steps on one is thrown from where they stand to the
    //                        middle of the next (Throw) - pad, pad, pad, CP4. Nothing to time, no dive.
    //   the glass stones     every square holds and turns gold (GuessBridge, as since R703) and spreads over the gaps round
    //                        it: half way to the next row, to the middle, to the dais's edge and the balcony's, so the
    //                        fourteen become one gold floor 4.8 m wide (Spread).
    //
    // Section frame (GrandStairHallBuilder's): x east, z north, y up; angles round the hall's hub anticlockwise from +x,
    // a yaw (Unity's) clockwise from +z.
    public static class StairHallEasyRules
    {
        static double Clamp01(double u) => u < 0.0 ? 0.0 : u > 1.0 ? 1.0 : u;

        public static double Smooth(double u)
        {
            u = Clamp01(u);
            return u * u * (3.0 - 2.0 * u);
        }

        // ------------------------------------------------------------------ the hall's spiral (GrandStairHallBuilder; keep in step)

        public const double HubX = 0.0, HubZ = 92.0, SpiralFrom = 297.0, SpiralTo = 717.0, SpiralOuter = 28.75, SpiralInner = 10.0;

        public static double SpiralRadius(double phi) => SpiralOuter + (SpiralInner - SpiralOuter) * (phi - SpiralFrom) / (SpiralTo - SpiralFrom);

        // The way's middle line at phi, `outwards` off it.
        public static void OnSpiral(double phi, double outwards, out double x, out double z)
        {
            double a = phi * Math.PI / 180.0, r = SpiralRadius(phi) + outwards;
            x = HubX + r * Math.Cos(a);
            z = HubZ + r * Math.Sin(a);
        }

        // Its heading going up (anticlockwise) as a yaw: along the spiral as it narrows (7.6 degrees in from round the hub at
        // the dive landings), the way the walkway's slabs follow it on the whole.
        public static double HeadingYaw(double phi)
        {
            double a = phi * Math.PI / 180.0, r = SpiralRadius(phi);
            double drawIn = (SpiralInner - SpiralOuter) / (SpiralTo - SpiralFrom) * 180.0 / Math.PI;   // m of radius a radian
            double dx = drawIn * Math.Cos(a) - r * Math.Sin(a), dz = drawIn * Math.Sin(a) + r * Math.Cos(a);
            return Math.Atan2(dx, dz) * 180.0 / Math.PI;
        }

        // ------------------------------------------------------------------ beat 4: the stone path

        public const float StoneRestSeconds = 2.5f;                  // the bobbing stones ease to their middle (ObstacleMotion.RestAt)
        public const float StoneRiseAt = .3f, StoneRiseSeconds = 2.2f; // the small stones come up from StoneDeep under their place
        public const float StoneDeep = 1.8f, StoneThick = .25f;      // a small stone is half as thick as a floating one
        public const double StoneTuck = .03;                         // past each edge it meets, so no hairline shows either side

        // A straight top edge: (X0, Z0) its end nearer the hub, Top its height.
        public struct Edge
        {
            public double X0, Z0, X1, Z1, Top;
            public double Length => Math.Sqrt((X1 - X0) * (X1 - X0) + (Z1 - Z0) * (Z1 - Z0));
        }

        // A small stone's top: corners in order round it - a's inner, a's outer, b's outer, b's inner.
        public struct Quad
        {
            public double X0, Z0, X1, Z1, X2, Z2, X3, Z3, Top;

            public void Corner(int i, out double x, out double z)
            {
                switch (i & 3)
                {
                    case 0: x = X0; z = Z0; break;
                    case 1: x = X1; z = Z1; break;
                    case 2: x = X2; z = Z2; break;
                    default: x = X3; z = Z3; break;
                }
            }

            // Inside it, seen from above (it is convex).
            public bool Holds(double x, double z)
            {
                int sign = 0;
                for (int i = 0; i < 4; i++)
                {
                    Corner(i, out double ax, out double az);
                    Corner(i + 1, out double bx, out double bz);
                    double cross = (bx - ax) * (z - az) - (bz - az) * (x - ax);
                    int s = cross > 1e-9 ? 1 : cross < -1e-9 ? -1 : 0;
                    if (s == 0) continue;
                    if (sign == 0) sign = s;
                    else if (s != sign) return false;
                }
                return true;
            }

            // Every corner turns the same way.
            public bool Convex
            {
                get
                {
                    int sign = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        Corner(i, out double ax, out double az);
                        Corner(i + 1, out double bx, out double bz);
                        Corner(i + 2, out double cx, out double cz);
                        double cross = (bx - ax) * (cz - bz) - (bz - az) * (cx - bx);
                        int s = cross > 0 ? 1 : -1;
                        if (sign == 0) sign = s;
                        else if (s != sign) return false;
                    }
                    return true;
                }
            }
        }

        static double Dist2(double ax, double az, double bx, double bz) => (ax - bx) * (ax - bx) + (az - bz) * (az - bz);

        public static Edge Ordered(double ax, double az, double bx, double bz, double top)
        {
            bool swap = Dist2(ax, az, HubX, HubZ) > Dist2(bx, bz, HubX, HubZ);
            return swap ? new Edge { X0 = bx, Z0 = bz, X1 = ax, Z1 = az, Top = top }
                        : new Edge { X0 = ax, Z0 = az, X1 = bx, Z1 = bz, Top = top };
        }

        // The top edge of a square stone (its middle x, z, turned `yaw`, `half` its half side, its top `top`) that faces
        // the point (tx, tz): the side whose outward normal leans most toward it.
        public static Edge Facing(double x, double z, double yaw, double half, double top, double tx, double tz)
        {
            double a = yaw * Math.PI / 180.0;
            double fx = Math.Sin(a), fz = Math.Cos(a);      // its +z
            double rx = Math.Cos(a), rz = -Math.Sin(a);     // its +x
            double dx = tx - x, dz = tz - z;
            double alongR = dx * rx + dz * rz, alongF = dx * fx + dz * fz;
            double nx, nz, ux, uz;
            if (Math.Abs(alongR) >= Math.Abs(alongF))
            {
                double s = alongR >= 0.0 ? 1.0 : -1.0;
                nx = rx * s; nz = rz * s; ux = fx; uz = fz;
            }
            else
            {
                double s = alongF >= 0.0 ? 1.0 : -1.0;
                nx = fx * s; nz = fz * s; ux = rx; uz = rz;
            }
            double cx = x + nx * half, cz = z + nz * half;
            return Ordered(cx - ux * half, cz - uz * half, cx + ux * half, cz + uz * half, top);
        }

        // The piece of `line` (taken as endless, at its own height) facing `to`: the feet of the perpendiculars from to's ends
        // - the end of the curving stair or the north landing across from a stone.
        public static Edge Nearest(Edge line, Edge to)
        {
            double ux = line.X1 - line.X0, uz = line.Z1 - line.Z0, l2 = ux * ux + uz * uz;
            if (l2 < 1e-12) return line;
            double t0 = ((to.X0 - line.X0) * ux + (to.Z0 - line.Z0) * uz) / l2;
            double t1 = ((to.X1 - line.X0) * ux + (to.Z1 - line.Z0) * uz) / l2;
            return Ordered(line.X0 + ux * t0, line.Z0 + uz * t0, line.X0 + ux * t1, line.Z0 + uz * t1, line.Top);
        }

        // The small stone across the gap from edge a to edge b: each corner `tuck` past its edge (away from the other
        // side), the top halfway between the two.
        public static Quad Between(Edge a, Edge b, double tuck)
        {
            void Back(double px, double pz, double qx, double qz, out double x, out double z)
            {
                double dx = px - qx, dz = pz - qz, l = Math.Sqrt(dx * dx + dz * dz);
                x = l > 1e-9 ? px + dx / l * tuck : px;
                z = l > 1e-9 ? pz + dz / l * tuck : pz;
            }
            var q = new Quad { Top = (a.Top + b.Top) * .5 };
            Back(a.X0, a.Z0, b.X0, b.Z0, out q.X0, out q.Z0);
            Back(a.X1, a.Z1, b.X1, b.Z1, out q.X1, out q.Z1);
            Back(b.X1, b.Z1, a.X1, a.Z1, out q.X2, out q.Z2);
            Back(b.X0, b.Z0, a.X0, a.Z0, out q.X3, out q.Z3);
            return q;
        }

        // A floating stone as the hall's art turns it (Course01v4Builder.FloatingPad: a square, its +z pointing out from the
        // hub): its middle at rest, turned `Yaw`, `Half` its half side, its top.
        public struct Square
        {
            public double X, Z, Yaw, Half, Top;
        }

        static Edge FacingOf(Square s, double tx, double tz) => Facing(s.X, s.Z, s.Yaw, s.Half, s.Top, tx, tz);

        // A point a little along the way from a square (way +1 up the spiral, -1 back down): round the hub at its radius.
        public static void Along(Square s, double way, out double x, out double z)
        {
            double dx = s.X - HubX, dz = s.Z - HubZ, r = Math.Sqrt(dx * dx + dz * dz);
            double a = Math.Atan2(dz, dx) + way * 6.0 * Math.PI / 180.0;
            x = HubX + r * Math.Cos(a);
            z = HubZ + r * Math.Sin(a);
        }

        // The small stones of the path, in order up the way: from `stair` (the curving stair's top end, null for none) to
        // the first square, between each two, from the last to `landing` (the north landing's start, null for none).
        public static List<Quad> StonePath(IList<Square> squares, Edge? stair, Edge? landing, double tuck)
        {
            var path = new List<Quad>();
            int n = squares.Count;
            if (n == 0) return path;
            if (stair.HasValue)
            {
                Along(squares[0], -1.0, out double bx, out double bz);
                var back = FacingOf(squares[0], bx, bz);
                path.Add(Between(Nearest(stair.Value, back), back, tuck));
            }
            for (int i = 0; i + 1 < n; i++)
                path.Add(Between(FacingOf(squares[i], squares[i + 1].X, squares[i + 1].Z), FacingOf(squares[i + 1], squares[i].X, squares[i].Z), tuck));
            if (landing.HasValue)
            {
                Along(squares[n - 1], 1.0, out double fx, out double fz);
                var front = FacingOf(squares[n - 1], fx, fz);
                path.Add(Between(front, Nearest(landing.Value, front), tuck));
            }
            return path;
        }

        // ------------------------------------------------------------------ beat 5: the gold jump pads

        public const double LandingTop = 14.0, NorthLandingTop = 11.5;
        // Where (phi): the 02 pad as built, the middles of dive landings 1 and 2 (500..522, 533.1..548) and of landing 3
        // (560.3..575, CP4 at 569) where the last throw comes down. The dive landings are 3 m wide (1.5 either side).
        public const double FirstPad = 476.0, PadA = 511.0, PadB = 540.55, LastSpot = 567.65;
        public const double DiveHalfWidth = 1.5;
        public const float PadDeck = .41f;          // a 02 jump pad's deck over its root (Course01v4Builder.PadDeck)
        public const float PadLift = .03f;          // its deck over the floor it is set in: a step nobody trips on
        public const float PadSide = 3f;            // a 02 jump pad's deck, square
        public const float GoldPadSide = 2.6f;      // a gold pad's: the 02 pad drawn smaller, so it stays on a 3 m landing's slabs
        public const double FirstUp = 9.0;          // m/s up, the 02 pad as built (GrandStairHallBuilder.JumpPad)
        public const double PadUp = 7.5;            // the gold pads: lower, so the throw is short and sure (apex 2.9 m)
        public const float PadRiseAt = .3f, PadRiseSeconds = 1.2f, PadSunk = .45f;   // a gold pad's deck comes up from PadSunk under
        public const float PadCooldown = .7f;       // s before one pad throws the same piece again (ObstacleSurface's)

        // The throw from (fx, fy, fz) that comes down on (tx, ty, tz): `up` m/s up (more if that would not reach the
        // target's height), the level speed that covers the distance in the time the arc takes to come back down to the
        // target's height, gravity `g`. Returns the flight time.
        public static double Throw(double fx, double fy, double fz, double tx, double ty, double tz, double up, double g,
                                   out double vx, out double vy, out double vz)
        {
            double rise = ty - fy;
            vy = rise > 0.0 ? Math.Max(up, Math.Sqrt(2.0 * g * rise) + .5) : up;
            double t = (vy + Math.Sqrt(Math.Max(0.0, vy * vy - 2.0 * g * rise))) / g;
            vx = (tx - fx) / t;
            vz = (tz - fz) / t;
            return t;
        }

        // ------------------------------------------------------------------ beat 8: the glass spread

        public const float GlassSpreadAt = .3f, GlassSpreadSeconds = 1.0f;
        public const int ArcSteps = 8;

        // A glass square's extent (section frame).
        public struct Pane
        {
            public double X0, X1, Z0, Z1;
        }

        // A piece a square spreads: its outline (x, z pairs round it), the edge of the square it grows out of
        // (AnchorX, AnchorZ: a point on it) and the way it grows (DirX, DirZ: a unit axis, x or z).
        public sealed class Strip
        {
            public int Row, Side;            // Side -1 the west square, +1 the east
            public string Kind;              // "middle", "front" (toward the dais), "back" (toward the balcony)
            public double AnchorX, AnchorZ, DirX, DirZ;
            public readonly List<double> Outline = new List<double>();

            public void Add(double x, double z)
            {
                Outline.Add(x);
                Outline.Add(z);
            }

            public int Corners => Outline.Count / 2;

            public void MinMax(out double x0, out double x1, out double z0, out double z1)
            {
                x0 = z0 = double.MaxValue;
                x1 = z1 = double.MinValue;
                for (int i = 0; i < Outline.Count; i += 2)
                {
                    x0 = Math.Min(x0, Outline[i]); x1 = Math.Max(x1, Outline[i]);
                    z0 = Math.Min(z0, Outline[i + 1]); z1 = Math.Max(z1, Outline[i + 1]);
                }
            }

            // Inside it, seen from above (even-odd).
            public bool Holds(double x, double z)
            {
                bool inside = false;
                int n = Corners;
                for (int i = 0, j = n - 1; i < n; j = i++)
                {
                    double xi = Outline[2 * i], zi = Outline[2 * i + 1], xj = Outline[2 * j], zj = Outline[2 * j + 1];
                    if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) inside = !inside;
                }
                return inside;
            }
        }

        // The dais's edge at x (its north side), where the first row's glass meets it.
        public static double DaisEdge(double x, double daisX, double daisZ, double radius)
        {
            double dx = x - daisX;
            return daisZ + Math.Sqrt(Math.Max(0.0, radius * radius - dx * dx));
        }

        // What each square spreads over: rows from the dais north, west and east squares of a row; the middle is half way
        // between the row's two inner edges, a row's reach half way to the next row (or the dais's edge, the balcony's).
        public static List<Strip> Spread(Pane[] west, Pane[] east, double daisX, double daisZ, double daisRadius, double balconyZ)
        {
            var strips = new List<Strip>();
            int rows = Math.Min(west.Length, east.Length);
            for (int r = 0; r < rows; r++)
            {
                double middle = (west[r].X1 + east[r].X0) * .5;
                double start = r == 0 ? double.NaN : (Math.Max(west[r - 1].Z1, east[r - 1].Z1) + Math.Min(west[r].Z0, east[r].Z0)) * .5;
                double end = r == rows - 1 ? balconyZ : (Math.Max(west[r].Z1, east[r].Z1) + Math.Min(west[r + 1].Z0, east[r + 1].Z0)) * .5;
                for (int s = -1; s <= 1; s += 2)
                {
                    var p = s < 0 ? west[r] : east[r];
                    double inner = s < 0 ? p.X1 : p.X0, outer = s < 0 ? p.X0 : p.X1;
                    double from(double x) => r == 0 ? DaisEdge(x, daisX, daisZ, daisRadius) : start;

                    // To the middle, the whole row's reach long.
                    var mid = new Strip { Row = r, Side = s, Kind = "middle", AnchorX = inner, AnchorZ = (p.Z0 + p.Z1) * .5, DirX = -s, DirZ = 0.0 };
                    mid.Add(inner, end);
                    mid.Add(middle, end);
                    StartLine(mid, middle, inner, from);
                    if (Math.Abs(middle - inner) > 1e-6) strips.Add(mid);

                    // Toward the dais (or the row before), the square's own width.
                    var front = new Strip { Row = r, Side = s, Kind = "front", AnchorX = (inner + outer) * .5, AnchorZ = p.Z0, DirX = 0.0, DirZ = -1.0 };
                    front.Add(outer, p.Z0);
                    front.Add(inner, p.Z0);
                    StartLine(front, inner, outer, from);
                    strips.Add(front);

                    // Toward the balcony (or the next row).
                    var back = new Strip { Row = r, Side = s, Kind = "back", AnchorX = (inner + outer) * .5, AnchorZ = p.Z1, DirX = 0.0, DirZ = 1.0 };
                    back.Add(inner, p.Z1);
                    back.Add(outer, p.Z1);
                    back.Add(outer, end);
                    back.Add(inner, end);
                    if (end - p.Z1 > 1e-6) strips.Add(back);
                }
            }
            return strips;
        }

        // A strip's start line from x a to x b (the dais's curve in the first row: ArcSteps pieces).
        static void StartLine(Strip strip, double a, double b, Func<double, double> start)
        {
            for (int i = 0; i <= ArcSteps; i++)
            {
                double x = a + (b - a) * i / ArcSteps;
                strip.Add(x, start(x));
            }
        }
    }
}

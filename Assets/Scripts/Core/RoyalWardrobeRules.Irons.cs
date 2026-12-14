using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's ironing board (R1062; the user, 12-14: "예복걸이 코스를 3개가 아니라 2개로만 만들고 첫 번째랑 두
    // 번째 예복거리 사이에 있는 승강장을 좀 더 넓게 만들어서 그것을 다리미 질을 하는 코스로"): the floor between the two
    // robe rails, a giant ironing board with a dress laid on it. The dress lies in wrinkles to hop; three irons go about
    // pressing them flat, and whoever an iron meets is thrown along its way and knocked down - off the board's open sides,
    // if it comes to that, and back to the board's south end. The ironing floor of R1055 (the user's of 12-10: a dress on
    // the hall's floor, irons that press its wrinkles; out in R1057) come back smaller, and on the way instead of under it.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the board

        // The rails' floor 1 (Robes.cs): BoardHalf either side of the middle line from BoardZ0 to NoseZ0, then its nose,
        // narrowing to NoseHalf at BoardZ1 where the tongue under the second rail starts. Its long sides are open; its south
        // edge is railed but at the tongue. The south strip (to FieldZ0) and the nose are left alone by the irons: the
        // checkpoints stand there.
        public const double BoardZ0 = TableZ1 + 2 * RailReach, BoardDeep = 26.8, BoardZ1 = BoardZ0 + BoardDeep, BoardHalf = 9, BoardThick = 0.8,
                            NoseDeep = 6, NoseZ0 = BoardZ1 - NoseDeep, NoseHalf = 4.5, FieldZ0 = BoardZ0 + 3.5, FieldZ1 = NoseZ0;
        public const double BoardY = ChestY + RailClimb;

        // How far the board reaches either side of the middle line at z.
        public static double BoardHalfAt(double z) =>
            z <= NoseZ0 ? BoardHalf : BoardHalf + (NoseHalf - BoardHalf) * Math.Min(1.0, (z - NoseZ0) / NoseDeep);

        // ------------------------------------------------------------------ the wrinkles

        // RidgeRows ridges across the dress, RidgePitch apart from RidgeZ0, each cut in RidgeCols cells RidgeCell long
        // (RidgeTall high - a hop - and RidgeThick through). An iron passing over a cell presses it flat (RidgeDown), it stays
        // flat RidgeHold after the iron has left it, and it crumples up again in RidgeUp: behind an iron lies a flat lane for
        // a while, the fast way and the risky one. A cell flat sinks RidgeSink, just under the dress. Which cells an iron
        // covers when is worked out once from the irons' paths (RidgeLead round each iron's sole, sampled every RidgeSample
        // of IronPeriod, the one period every iron's path repeats in).
        public const int RidgeRows = 6, RidgeCols = 9;
        public const double RidgeZ0 = FieldZ0 + 1.2, RidgePitch = 2.9, RidgeCell = 2, RidgeTall = 0.45, RidgeThick = 0.8, RidgeSink = RidgeTall + 0.02;
        public const double RidgeDown = 0.1, RidgeHold = 0.6, RidgeUp = 0.6, RidgeLead = 1.0, RidgeSample = 0.05;

        public static double RidgeX(int col) => -BoardHalf + RidgeCell * (col + 0.5);
        public static double RidgeZ(int row) => RidgeZ0 + RidgePitch * row;

        // ------------------------------------------------------------------ the irons

        // Three irons, a sole IronWide by IronLong (long along the way it faces), IronTall high, each on its own path, all
        // repeating in IronPeriod:
        //   0  the south shuttle   east and west across the board at IronShuttleZ[0], IronShuttleX either side of the middle
        //                          line: IronSlide[0] a leg (eased), IronDwell[0] at either end.
        //   1  the oval            about (0, IronOvalZ), IronOvalWide by IronOvalDeep, once round in IronPeriod / 2, facing
        //                          the way it goes.
        //   2  the north shuttle   as the south one at IronShuttleZ[1], quicker, and at the other end when the first sets out.
        // A hit throws along the iron's way at IronHitAlong and up at IronHitUp, and knocks down. A shuttle's lamp blinks
        // IronCue before it leaves an end.
        public const double IronWide = 2.6, IronLong = 4.0, IronTall = 2.2, IronPeriod = 24;
        public const int IronCount = 3, IronOval = 1;
        public const double IronShuttleX = 6.4, IronOvalZ = FieldZ0 + 8.7, IronOvalWide = 5.2, IronOvalDeep = 1.6, IronOvalTurn = IronPeriod / 2;
        public static readonly double[] IronShuttleZ = { FieldZ0 + 3.0, 0, FieldZ1 - 3.0 };
        public static readonly double[] IronSlide = { 3.0, 0, 2.2 }, IronDwell = { 1.0, 0, 0.8 }, IronLag = { 0, 0, 3.0 };
        public const double IronHitAlong = 3.5, IronHitUp = 1.5, IronCue = 0.5;

        static bool Shuttles(int i) => i != IronOval;
        public static double IronCycle(int i) => Shuttles(i) ? 2 * (IronSlide[i] + IronDwell[i]) : IronOvalTurn;

        // A shuttle's place in its cycle: the time since it last left an end, and whether it is going back.
        static double IronTau(int i, double t, out bool back)
        {
            double half = IronSlide[i] + IronDwell[i], tau = Wrap(t - IronLag[i], 2 * half);
            back = tau >= half;
            return back ? tau - half : tau;
        }

        // How far along its leg a shuttle is (0 the west end, 1 the east).
        static double ShuttleShare(int i, double t)
        {
            double tau = IronTau(i, t, out bool back), u = Smooth(Math.Min(1, tau / IronSlide[i]));
            return back ? 1 - u : u;
        }

        static double OvalTurns(double t) => 2 * Math.PI * Wrap(t, IronOvalTurn) / IronOvalTurn;

        public static double IronXAt(int i, double t) =>
            Shuttles(i) ? -IronShuttleX + 2 * IronShuttleX * ShuttleShare(i, t) : IronOvalWide * Math.Cos(OvalTurns(t));

        public static double IronZAt(int i, double t) => Shuttles(i) ? IronShuttleZ[i] : IronOvalZ - IronOvalDeep * Math.Sin(OvalTurns(t));

        // The way an iron faces (degrees from +z toward +x): a shuttle always east (it goes back as it came), the oval's
        // along its path.
        public static double IronYaw(int i, double t)
        {
            if (Shuttles(i)) return 90;
            double a = OvalTurns(t);
            return Math.Atan2(-IronOvalWide * Math.Sin(a), -IronOvalDeep * Math.Cos(a)) * 180.0 / Math.PI;
        }

        public static bool IronMoving(int i, double t) => !Shuttles(i) || IronTau(i, t, out _) < IronSlide[i];

        // How fast an iron goes (m/s).
        public static double IronSpeed(int i, double t)
        {
            double dx = IronXAt(i, t + 0.005) - IronXAt(i, t - 0.005), dz = IronZAt(i, t + 0.005) - IronZAt(i, t - 0.005);
            return Math.Sqrt(dx * dx + dz * dz) / 0.01;
        }

        // The lamp on an iron's lid: red while it moves, blinking IronCue before a shuttle leaves an end.
        public static Cue IronCueAt(int i, double t)
        {
            if (!Shuttles(i)) return Cue.Stop;
            double tau = IronTau(i, t, out _), stop = IronSlide[i] + IronDwell[i];
            if (tau < IronSlide[i]) return Cue.Stop;
            return tau >= stop - IronCue ? Cue.Warn : Cue.Off;
        }

        // Whether iron i's sole, grown by `grow` all round, overlaps the box x0..x1 by z0..z1 at `t` (separating axes).
        public static bool IronOver(int i, double t, double grow, double x0, double x1, double z0, double z1)
        {
            double cx = IronXAt(i, t), cz = IronZAt(i, t), yaw = IronYaw(i, t) * Math.PI / 180.0;
            double hw = IronWide / 2 + grow, hl = IronLong / 2 + grow;
            // The sole's own axes: across (x) and along (z) in its frame, in the section frame.
            double ax = Math.Cos(yaw), az = -Math.Sin(yaw), lx = Math.Sin(yaw), lz = Math.Cos(yaw);
            double bx = (x0 + x1) / 2, bz = (z0 + z1) / 2, bw = (x1 - x0) / 2, bd = (z1 - z0) / 2;
            double dx = bx - cx, dz = bz - cz;
            // The box's axes.
            if (Math.Abs(dx) > bw + Math.Abs(ax) * hw + Math.Abs(lx) * hl) return false;
            if (Math.Abs(dz) > bd + Math.Abs(az) * hw + Math.Abs(lz) * hl) return false;
            // The sole's axes.
            if (Math.Abs(dx * ax + dz * az) > hw + bw * Math.Abs(ax) + bd * Math.Abs(az)) return false;
            if (Math.Abs(dx * lx + dz * lz) > hl + bw * Math.Abs(lx) + bd * Math.Abs(lz)) return false;
            return true;
        }

        // Whether any iron's sole, grown by `grow`, lies over the point at `t`: where a bot does not want to be.
        public static bool IronNear(double x, double z, double t, double grow)
        {
            for (int i = 0; i < IronCount; i++)
                if (IronOver(i, t, grow, x, x, z, z)) return true;
            return false;
        }

        // Every cell's spans of being covered by an iron within one IronPeriod (seconds from a whole number of periods; a
        // span that runs over a period's end starts before 0), worked out once.
        static double[][] ridgeFrom, ridgeTo;

        static void RidgeSpans()
        {
            if (ridgeFrom != null) return;
            int steps = (int)Math.Round(IronPeriod / RidgeSample), cells = RidgeRows * RidgeCols;
            var from = new double[cells][];
            var to = new double[cells][];
            var covered = new bool[steps];
            var a = new System.Collections.Generic.List<double>();
            var b = new System.Collections.Generic.List<double>();
            for (int cell = 0; cell < cells; cell++)
            {
                int row = cell / RidgeCols, col = cell % RidgeCols;
                double x0 = RidgeX(col) - RidgeCell / 2, x1 = x0 + RidgeCell, z0 = RidgeZ(row) - RidgeThick / 2, z1 = z0 + RidgeThick;
                bool any = false;
                for (int s = 0; s < steps; s++)
                {
                    double t = s * RidgeSample;
                    bool on = false;
                    for (int i = 0; i < IronCount && !on; i++) on = IronOver(i, t, RidgeLead, x0, x1, z0, z1);
                    covered[s] = on;
                    any |= on;
                }
                a.Clear();
                b.Clear();
                if (any)
                {
                    bool all = true;
                    foreach (bool c in covered) all &= c;
                    if (all)
                    {
                        a.Add(-IronPeriod);
                        b.Add(2 * IronPeriod);
                    }
                    else
                    {
                        // Start the walk at a step that is not covered, so no span is cut in two.
                        int first = 0;
                        while (covered[first]) first++;
                        for (int k = 1; k <= steps; k++)
                        {
                            int s = (first + k) % steps, prev = (first + k - 1) % steps;
                            if (covered[s] && !covered[prev])
                            {
                                int end = s;
                                while (covered[(end + 1) % steps]) end = (end + 1) % steps;
                                double start = s * RidgeSample, stop = (end + 1) * RidgeSample;
                                if (stop <= start) stop += IronPeriod;
                                a.Add(start);
                                b.Add(stop);
                            }
                        }
                    }
                }
                from[cell] = a.ToArray();
                to[cell] = b.ToArray();
            }
            ridgeTo = to;
            ridgeFrom = from;
        }

        // How many times within one IronPeriod an iron passes over a cell (validators and tests).
        public static int RidgePasses(int row, int col)
        {
            RidgeSpans();
            return ridgeFrom[row * RidgeCols + col].Length;
        }

        // How flat a cell is (0 crumpled .. 1 pressed flat) at `t`: of every pass of an iron, the most - pressing down from the
        // pass's start, flat until RidgeHold after its end, crumpling up over RidgeUp.
        public static double RidgeFlat(int row, int col, double t)
        {
            RidgeSpans();
            int cell = row * RidgeCols + col;
            double[] from = ridgeFrom[cell], to = ridgeTo[cell];
            if (from.Length == 0) return 0;
            double tau = Wrap(t, IronPeriod), best = 0;
            for (int k = 0; k < from.Length && best < 1; k++)
                for (int n = -1; n <= 1; n++)
                {
                    double start = from[k] + n * IronPeriod, end = to[k] + n * IronPeriod, f;
                    if (tau < start) continue;
                    if (tau < start + RidgeDown) f = (tau - start) / RidgeDown;
                    else if (tau <= end + RidgeHold) f = 1;
                    else if (tau < end + RidgeHold + RidgeUp) f = 1 - (tau - end - RidgeHold) / RidgeUp;
                    else f = 0;
                    if (f > best) best = f;
                }
            return Math.Min(1.0, best);
        }

        // The top of a cell at `t`.
        public static double RidgeTop(int row, int col, double t) => BoardY + RidgeTall - RidgeSink * RidgeFlat(row, col, t);
    }
}

using System;

namespace ChessFight.Network
{
    // The Royal Carriage Yard's sorting yard, R662 (the user: "2구역의 세로길이를 현재의 1.5배 정도 늘려주고 조금 더 재구성",
    // "좌우로 한칸씩 이동하며 플레이어를 방해하는 장애물과 말고도 다른 매커니즘의 장애물이 한두개 정도는 더"): the
    // machines' motion, worked out from numbers alone so every PC moves them alike from the shared obstacle clock and the
    // Core tests check them without Unity.
    //   cranes   R1175 (the user: "목재 크레인은 사실상 의미가 없는 장애물 ... 좀 더 의미있는 장애물로"; they swept low beams over
    //            an open floor): two treadwheel cranes carry the only way over a log pond - a log raft each, set down as a
    //            bridge at one dock, hoisted, slewed over the heads to its other dock and set down again.
    //   berth    R1175 ("너무 느리고 단순해서 피하기도 너무 쉬워"): five gateways in a wall of crates, a chest stamping in each.
    //   hoists   counterweighted loft hoists in pairs: a pallet sits down (boarded), rises to the loft deck, sits up
    //            there, comes down; its partner does the same half a period later, so one of each pair is always at an
    //            end and one is down whenever the other is up.
    // Map numbers are in the sorting yard's own frame (z north, the arena starting at z 106).
    public static class SortingYardRules
    {
        // ------------------------------------------------------------------ the raft cranes

        // One crane's work (R1175): a log raft set down over the log pond as a bridge at one dock, hoisted over everyone's
        // heads, slewed to its other dock, set down there, and back.
        public struct RaftCrane
        {
            public double HeadingA, HeadingB;       // Unity yaw of the two docks, degrees: 0 points along +x, -90 along +z (north)
            public double Dock, Raise, Swing, Ramp; // s: lying there, hoisted (and lowered), slewed, the slew's ease at each end
            public double Height;                   // m the raft is hoisted
            public double Phase;                    // s added to the clock
        }

        // How far through a slew (0..1) `t` seconds into it: `ramp` seconds to full turning speed, a steady turn, `ramp`
        // seconds to a stop - smooth at both ends (the load is lifted off and set down, never jerked).
        public static double Profile(double t, double seconds, double ramp)
        {
            double s = Math.Max(1e-3, seconds), r = Math.Max(0.0, Math.Min(ramp, s * .5));
            if (t <= 0.0) return 0.0;
            if (t >= s) return 1.0;
            double v = 1.0 / (s - r);
            if (t < r) return .5 * v / r * t * t;
            if (t < s - r) return .5 * v * r + v * (t - r);
            double left = s - t;
            return 1.0 - .5 * v / r * left * left;
        }

        // From one setting down to the next at the other dock.
        public static double Half(in RaftCrane c) => Math.Max(.1, c.Dock + 2.0 * c.Raise + c.Swing);

        // Which leg `time` is in (even: from dock A) and the seconds into it.
        static double Leg(in RaftCrane c, double time, out bool fromB)
        {
            double half = Half(c), t = time + c.Phase, k = Math.Floor(t / half);
            fromB = k - 2.0 * Math.Floor(k * .5) > .5;
            return t - k * half;
        }

        public static double RaftHeading(in RaftCrane c, double time)
        {
            double u = Leg(c, time, out bool fromB) - c.Dock - c.Raise;
            double from = fromB ? c.HeadingB : c.HeadingA, to = fromB ? c.HeadingA : c.HeadingB;
            return from + (to - from) * Profile(u, c.Swing, c.Ramp);
        }

        // How far the raft is hoisted over where it lies as the bridge (m).
        public static double RaftLift(in RaftCrane c, double time)
        {
            double u = Leg(c, time, out _) - c.Dock;
            if (u <= 0.0) return 0.0;
            if (u < c.Raise) return c.Height * Smooth(u / c.Raise);
            u -= c.Raise + c.Swing;
            return u <= 0.0 ? c.Height : c.Height * (1.0 - Smooth(u / Math.Max(1e-3, c.Raise)));
        }

        // Seconds the raft still lies as a bridge (0: it is in the air).
        public static double DockedFor(in RaftCrane c, double time) => Math.Max(0.0, c.Dock - Leg(c, time, out _));

        // Seconds until the raft is next set down (0 while it lies).
        public static double DocksIn(in RaftCrane c, double time)
        {
            double u = Leg(c, time, out _);
            return u < c.Dock ? 0.0 : Half(c) - u;
        }

        // The dock the raft lies at, or is on its way to from the moment it lifts: true for B.
        public static bool AtB(in RaftCrane c, double time)
        {
            double u = Leg(c, time, out bool fromB);
            return u < c.Dock ? fromB : !fromB;
        }

        // The easy way: the moment, from `clock` on, at which the raft lies at dock A (now, if it does): it stays there from
        // then on, on every PC, whenever each gave the relief.
        public static double SettlesAt(in RaftCrane c, double clock)
        {
            double u = Leg(c, clock, out bool fromB);
            if (!fromB && u < c.Dock) return clock;
            return clock + (fromB ? 1.0 : 2.0) * Half(c) - u + 1e-6;
        }

        // The direction a heading points (x, z).
        public static void Along(double heading, out double x, out double z)
        {
            double a = heading * Math.PI / 180.0;
            x = Math.Cos(a);
            z = -Math.Sin(a);
        }

        // The sorting yard's log pond (R1175, wall to wall between the timber stores) and its two cranes, mirrored, on drums on
        // its south bank at (+-CraneX, CraneZ): each lays its raft (CraneInner to CraneOuter from the mast, 2 CraneHalfWidth
        // wide, its top RaftTop over the floor: stepped onto) CraneAngle degrees either side of straight across (dock A the one
        // nearer the yard's middle), the east one
        // a quarter of the round behind, so one of them comes down soon after the other lifts.
        public const double CraneX = 9.5, CraneZ = 123.0, CraneDrum = 1.2, CraneInner = 2.0, CraneOuter = 10.4, CraneHalfWidth = .7;
        public const double PondZ0 = 125.6, PondZ1 = 131.3, RaftTop = .2, CraneAngle = 28.0, CraneHeight = 2.2;
        public const double CraneDock = 2.4, CraneRaise = .7, CraneSwing = 2.4, CraneRamp = 1.0;
        // The timber stores along both walls beside the field, from x +-StoreFront to the stalls, StoreZ0..StoreZ1.
        public const double StoreFront = 20.11, StoreZ0 = 121.8, StoreZ1 = 137.4;

        public static RaftCrane YardCrane(bool east, double dock = CraneDock, double raise = CraneRaise, double swing = CraneSwing)
        {
            var c = new RaftCrane
            {
                HeadingA = -90.0 + (east ? -CraneAngle : CraneAngle), HeadingB = -90.0 + (east ? CraneAngle : -CraneAngle),
                Dock = dock, Raise = raise, Swing = swing, Ramp = Math.Min(CraneRamp, swing * .5), Height = CraneHeight,
            };
            if (east) c.Phase = Half(c) * .5;
            return c;
        }

        // ------------------------------------------------------------------ the heavy berth

        // R1175: five gateways in a wall of crates across the yard, a chest stamping in each: held over it, dropped, lying in it
        // as a plug, hoisted. Each gateway's beat runs BerthShare of a round behind the one to its west, so its neighbours are
        // never down together and the open one moves.
        public const double BerthZ = 152.2, BerthPitch = 9.0, BerthOpening = 3.6, BerthHang = 3.0, BerthRadius = 2.5, BerthShare = .4;
        public const int Berths = 5;
        public const double BerthCarry = .2, BerthHold = 1.0, BerthFall = .4, BerthSit = .7, BerthHoist = 1.1;

        public static double BerthX(int i) => (i - (Berths - 1) * .5) * BerthPitch;
        public static double BerthPhase(int i, double period) => -period * (i * BerthShare - Math.Floor(i * BerthShare));

        // ------------------------------------------------------------------ loft hoists

        public struct Hoist
        {
            public double Down, Move;   // s sitting at each end, s moving between them
            public double Low, High;    // the plate's top down (walked onto) and up (flush with the loft deck), m
            public double Phase;        // s added to the clock
        }

        // The sorting yard's loft hoists (R662): two mirrored pairs in front of the loft, each pair an inner and an outer
        // pallet whose partners run half a period apart.
        public const double HoistDown = 2.2, HoistMove = 1.5, HoistLow = .22, HoistHigh = 2.40;
        public const double HoistZ0 = 134.97, HoistZ1 = 137.37, LoftZ0 = 137.4, LoftZ1 = 140.6;
        public static readonly double[] HoistInner = { .9, 3.27 }, HoistOuter = { 3.73, 6.13 };

        public static Hoist YardHoist(bool partner, double down = HoistDown, double move = HoistMove) =>
            new Hoist { Down = down, Move = move, Low = HoistLow, High = HoistHigh, Phase = partner ? down + move : 0.0 };

        public static double Period(in Hoist h) => 2.0 * (h.Down + h.Move);

        static double Smooth(double u)
        {
            u = Math.Max(0.0, Math.Min(1.0, u));
            return u * u * (3.0 - 2.0 * u);
        }

        // Where in its cycle a pallet is at `time` (0 .. Period).
        static double Cycle(in Hoist h, double time)
        {
            double p = Math.Max(.1, Period(h)), t = time + h.Phase;
            return t - Math.Floor(t / p) * p;
        }

        // The plate's top over the floor at `time`.
        public static double Top(in Hoist h, double time)
        {
            double u = Cycle(h, time), rise = h.High - h.Low;
            if (u < h.Down) return h.Low;
            u -= h.Down;
            if (u < h.Move) return h.Low + rise * Smooth(u / h.Move);
            u -= h.Move;
            if (u < h.Down) return h.High;
            u -= h.Down;
            return h.High - rise * Smooth(u / h.Move);
        }

        // Seconds the pallet still sits down from `time` (0 if it is not down then).
        public static double BoardingFor(in Hoist h, double time)
        {
            double u = Cycle(h, time);
            return u < h.Down ? h.Down - u : 0.0;
        }

        // Seconds until the pallet next sits down (0 while it is down).
        public static double NextBoarding(in Hoist h, double time)
        {
            double u = Cycle(h, time);
            return u < h.Down ? 0.0 : Period(h) - u;
        }

        // Seconds until the pallet next starts down from the deck (0 while it is coming down).
        public static double ComesDownIn(in Hoist h, double time)
        {
            double u = Cycle(h, time), start = 2.0 * h.Down + h.Move;
            if (u >= start) return 0.0;
            return start - u;
        }

        public static bool IsDown(in Hoist h, double time) => Cycle(h, time) < h.Down;
        public static bool IsUp(in Hoist h, double time) { double u = Cycle(h, time); return u >= h.Down + h.Move && u < 2.0 * h.Down + h.Move; }

        // The moment the pair started moving (or next starts) in the half period `time` is in, for the ratchet's clack and
        // the ropes' sound: `h` is the first pallet's schedule (its half periods start as it sits down or up).
        public static double SwapAt(in Hoist h, double time)
        {
            double half = Math.Max(.05, h.Down + h.Move), t = time + h.Phase;
            return Math.Floor(t / half) * half + h.Down - h.Phase;
        }

        // R1057 (the easy way, beat 6 of R1055: "판이 바닥 · 위에서 4초씩 머묾"): the same pallet sitting `down` s at each
        // end, its partner still half a period off. R1138: a beat of the clock alone, the same on every PC. (It carried on
        // from where the pallet was as this PC gave the relief: one that had come back into the match gave it later, and its
        // pallets stood up to 2.18 m from the host's until the end.) A pallet goes over to it at EasedFrom.
        public static Hoist Eased(in Hoist h, double down)
        {
            var e = h;
            e.Down = down;
            e.Phase = h.Phase / Math.Max(.1, Period(h)) * Period(e);
            return e;
        }

        // R1138: the moment a pallet goes over from `h` to its eased beat: the first from `relief` on at which it sits at the
        // same end by both - no jump - and by the eased one no less long, so it never starts sooner than its lamp has said.
        // PCs that gave the relief at different moments go over at different ones and move alike from the last of them on.
        // The yard's (2.2 s to 4 s): within 16.3 s. None found: never, and it keeps its beat.
        public static double EasedFrom(in Hoist h, in Hoist eased, double relief)
        {
            double t = relief;
            for (int i = 0; i < 64; i++)
            {
                double old = Sits(h, t, out bool up, out double next), now = Sits(eased, t, out bool upToo, out double nextToo);
                if (old > 0.0 && now >= old && up == upToo) return t;
                t = Math.Min(next, nextToo) + 1e-4;
            }
            return double.PositiveInfinity;
        }

        // The end a pallet sits at, or last sat at, at `time`; how long it still sits there (0 and below: it moves), and
        // when it next sits down at either.
        static double Sits(in Hoist h, double time, out bool up, out double next)
        {
            double half = h.Down + h.Move, u = Cycle(h, time);
            up = u >= half;
            if (up) u -= half;
            next = time + half - u;
            return h.Down - u;
        }
    }
}

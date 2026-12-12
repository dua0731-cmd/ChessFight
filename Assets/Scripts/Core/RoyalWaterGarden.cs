using System;

namespace ChessFight.Network
{
    // Pawn Rush early obstacle section 1-1, the royal water garden v31 (2026-11-02 user: the garden is one of the
    // obstacle prefabs like the grand stair hall; "회전 막대 사이즈를 줄이고 여러개로", a very hard shortcut off the
    // platforms, "팀 보트는 가로로 여러 개가 랜덤한 방향으로 움직여서 플레이어가 다음 보트로 넘어가면서", four lanes with
    // the boats well apart, both teams riding the same boats). The parts whose motion is worked out from numbers
    // alone live here, so every PC moves them alike from the round's seed and the shared obstacle clock, and the
    // Core tests check them without Unity:
    //   boats    four lanes across the reservoir, two boats a lane 24 m apart (18 m of water between them). The
    //            section's seed picks the lanes' ways (R1025: neighbours opposite) and each lane's speed (2.0,
    //            2.5 or 3.0 m/s). A boat runs out of sight under the tunnel at either end, sinks there, comes round
    //            under the water and rises in the other tunnel.
    //   geysers  eight jets along the canal walk and its ramp, firing one after another every 0.55 s (the far
    //            end first, a wave running at the pawns), each once every 4 s: 0.6 s of bubbling, then 1 s of jet.
    //   robots   the robot arms' 4.5 s swing: rest raised on their own side, wind up, sweep across the dyke just
    //            over the floor, hold over the water, swing back across, rest.
    public static class RoyalWaterGardenRules
    {
        // ------------------------------------------------------------------ boats

        public const int Lanes = 4, BoatsPerLane = 2, BoatSalt = 6;
        // Metres along a lane: the loop a boat goes round (x -24 .. 24 in the section), its length, where it is
        // out of sight (under a tunnel roof from |x| 18; it starts sinking past SightEdge and is DiveDepth down by
        // DiveEnd, before it wraps at Loop / 2).
        public const double Loop = 48.0, BoatLength = 6.0, SightEdge = 20.5, DiveEnd = 23.0, DiveDepth = 9.8;
        // R680 (the 6 vs 6 test: obstacles too easy): a quarter faster (were 1.6, 2.0, 2.4)
        public static readonly double[] Speeds = { 2.0, 2.5, 3.0 };

        public struct BoatLane
        {
            public int Dir;          // +1 east, -1 west
            public double Speed;     // m/s
            public double Offset;    // metres along the loop at time 0
        }

        public static double Spacing => Loop / BoatsPerLane;
        public static double WaterBetween => Spacing - BoatLength;

        // The lanes for a section seed: the same on every PC.
        //
        // R1025 (the 12-07 2 vs 2 test: "정원 코스에서 배 교차로가 확실히 나올 수 있게. 현재 교차가 안되는 상황으로 뽑히면
        // 속도가 계속 일정해서 계속 안만남"): a pawn crosses from lane to lane, south to north, so each lane's boats must
        // come alongside the next lane's. Two neighbouring lanes rolled the same way at the same speed kept their gap for
        // the whole round - if their boats were not alongside at the start they never were - and the same way at another
        // speed took up to 16 s to close it, longer than a boat stays in sight. Neighbouring lanes now always run opposite
        // ways (the south lane's way from the seed, then turn about): the next boat comes alongside at least every
        // Spacing / (2 x the slowest speed) = 6 s (NeighbourWait), and
        // its deck overlaps the next one's by 2 m or more for 2 s of every such pass. The speeds and offsets are rolled as before.
        public static BoatLane[] RollBoatLanes(int sectionSeed)
        {
            var rng = new SeededRandom(SeededSchedule.Hash(sectionSeed, BoatSalt));
            var lanes = new BoatLane[Lanes];
            int first = (rng.NextUInt() & 1u) == 0u ? 1 : -1;
            for (int i = 0; i < Lanes; i++)
            {
                lanes[i].Dir = (i & 1) == 0 ? first : -first;
                lanes[i].Speed = Speeds[rng.Next(Speeds.Length)];
                lanes[i].Offset = rng.Range(0.0, Spacing);
            }
            return lanes;
        }

        // The longest a boat of one lane waits for a boat of the next lane to come level with it again (their middles side
        // by side): the lanes run opposite ways, so they close at the two speeds together.
        public static double NeighbourWait(BoatLane a, BoatLane b) =>
            a.Dir == b.Dir ? (a.Speed == b.Speed ? double.PositiveInfinity : Spacing / Math.Abs(a.Speed - b.Speed)) : Spacing / (a.Speed + b.Speed);

        // Where boat `boat` of a lane is along it at `time` on the shared clock: -Loop/2 .. Loop/2 (the middle of
        // the reservoir is 0). The shared clock is Unix time in a match: kept in double all the way.
        public static double BoatX(BoatLane lane, int boat, double time)
        {
            double u = (lane.Offset + boat * Spacing + lane.Dir * lane.Speed * time) % Loop;
            if (u < 0) u += Loop;
            return u - Loop * .5;
        }

        // R531: whether a boat wraps round its loop (Loop / 2 to -Loop / 2, DiveDepth under the water) between two clock
        // times. That is a cut, not a motion (GardenBoat.JumpsBetween): swept as a motion the boat crossed the reservoir's
        // 48 m in one physics step, about 5760 m/s, and the physics engine's speculative contacts for so fast a body batted
        // pawns standing tens of metres away on the quay and the dyke into the sky (the 11-09 build test). A step moves a
        // boat a few centimetres, a wrap all but the whole loop.
        public static bool BoatWraps(BoatLane lane, int boat, double from, double to) =>
            Math.Abs(BoatX(lane, boat, to) - BoatX(lane, boat, from)) > Loop * .5;

        // How far below the deck's height a boat is at x: 0 in sight, sinking smoothly under the tunnels.
        public static double BoatDrop(double x)
        {
            double a = Math.Abs(x);
            if (a <= SightEdge) return 0;
            if (a >= DiveEnd) return DiveDepth;
            double t = (a - SightEdge) / (DiveEnd - SightEdge);
            return DiveDepth * t * t * (3 - 2 * t);
        }

        // ------------------------------------------------------------------ the pontoon (the easy way, R1056)

        // R1056 (the user's pick of R1055, 12-12: build the easy way only where a beat stays hard once its obstacle
        // stops - "배 다리처럼 장애물이 멈춘다고 해서 쉽게 건너지 못하는 곳들을 위주로 기획하면 돼"): when the section's easy
        // way opens the boats no longer go. The boatmen row each lane's two boats together into a pontoon across the
        // reservoir: one boat of every lane comes to the pontoon's line (x PontoonX), the other lies alongside it
        // PontoonBeside on along the lane's way (its stern 0.1 m off the first's bow), and planks are laid over the
        // 1.2 m of water between the lanes once both boats either side are in (GardenRelief).
        //   which boat   the one behind in the lane's way comes to the line, the one ahead to its side: neither passes the
        //                other, and the layout of every lane ({line, line + way x PontoonBeside}) is the same whichever of
        //                its boats comes to which place - two PCs that saw the way open a snapshot apart can only differ in
        //                that when a boat is right at the tunnels' wrap, and then only in which boat rows where for a while
        //   the rowing  from where it is and as fast as it was going, easing to a stop at its place (a cubic in time:
        //                the lane's speed at the start, none at the end, never faster than MoorTopSpeed), then still. A pure
        //                function of the clock time the way opened, so every PC rows them alike. Nothing wraps any more:
        //                a boat under a tunnel rises as it comes out (BoatDrop along its way).
        public const double PontoonX = 0, PontoonBeside = 6.1, MoorTopSpeed = 4.0, MoorMinSeconds = 2.5, MoorLongest = 10.0;

        public struct Moor
        {
            public double From;      // the clock time the way opened
            public double X0, V0;    // where the boat was along its lane then and how fast it went (m/s, + east)
            public double To;        // where it lies moored
            public double Seconds;   // how long it rows there
        }

        // Where boat `boat` of the lane lies moored when the way opens at `from`.
        public static double MoorTo(BoatLane lane, int boat, double from)
        {
            double x = BoatX(lane, boat, from), other = BoatX(lane, 1 - boat, from);
            bool behind = lane.Dir > 0 ? x < other : x > other;
            return behind ? PontoonX : PontoonX + lane.Dir * PontoonBeside;
        }

        public static Moor MoorPath(BoatLane lane, int boat, double from)
        {
            var m = new Moor { From = from, X0 = BoatX(lane, boat, from), V0 = lane.Dir * lane.Speed, To = MoorTo(lane, boat, from) };
            m.Seconds = MoorSeconds(m.X0, m.V0, m.To);
            return m;
        }

        // The shortest time (a quarter second at a time, at least MoorMinSeconds) the cubic takes without going faster
        // than MoorTopSpeed.
        public static double MoorSeconds(double x0, double v0, double to)
        {
            for (double t = MoorMinSeconds; t < MoorLongest * 2; t += .25)
                if (CubicTop(x0, v0, to, t) <= MoorTopSpeed) return t;
            return MoorLongest * 2;
        }

        // The cubic's speed is a quadratic in s = (time - from) / seconds: v0 + (6a - 4 v0) s + (3 v0 - 6a) s^2 with
        // a = (to - x0) / seconds, so its fastest is at s = 0 or where that turns.
        static double CubicTop(double x0, double v0, double to, double seconds)
        {
            double a = (to - x0) / seconds, b = 6 * a - 4 * v0, c = 3 * v0 - 6 * a;
            double top = Math.Abs(v0);
            if (Math.Abs(c) > 1e-12)
            {
                double s = -b / (2 * c);
                if (s > 0 && s < 1) top = Math.Max(top, Math.Abs(v0 + b * s + c * s * s));
            }
            return top;
        }

        // Where a moored boat is along its lane at `time` (before the way opened: where its lane had it, unwrapped).
        public static double MoorX(Moor m, double time)
        {
            if (time <= m.From) return m.X0 + m.V0 * (time - m.From);
            if (time >= m.From + m.Seconds) return m.To;
            double s = (time - m.From) / m.Seconds;
            return m.X0 + (m.To - m.X0) * s * s * (3 - 2 * s) + m.Seconds * m.V0 * s * (1 - s) * (1 - s);
        }

        // How fast it rows along its lane at `time` (m/s, + east).
        public static double MoorSpeed(Moor m, double time)
        {
            if (time <= m.From) return m.V0;
            if (time >= m.From + m.Seconds) return 0;
            return CubicSpeed(m.X0, m.V0, m.To, m.Seconds, (time - m.From) / m.Seconds);
        }

        static double CubicSpeed(double x0, double v0, double to, double seconds, double s) =>
            (to - x0) * 6 * s * (1 - s) / seconds + v0 * (1 - s) * (1 - 3 * s);

        // ------------------------------------------------------------------ geysers

        public const int Geysers = 8;
        // R680 (the 6 vs 6 test: obstacles too easy, their rounds too far apart): each once every 4 s (was 5) after
        // 0.6 s of bubbling (was 0.8). The step and the jet are as they were, so along the wave still at most two
        // neighbours are up at once; with the shorter cycle the far end starts again while the near end's last two
        // are still up - a third jet, but seven geysers away.
        public const double GeyserCycle = 4.0, GeyserStep = .55, GeyserWarn = .6, GeyserJet = 1.0;

        public enum Jet { Rest, Warn, Jet }

        // Geyser `order` (0 fires first) at `time`; `into` = seconds since that state began.
        public static Jet GeyserState(int order, double time, out double into)
        {
            double c = (time - order * GeyserStep) % GeyserCycle;
            if (c < 0) c += GeyserCycle;
            if (c < GeyserWarn) { into = c; return Jet.Warn; }
            if (c < GeyserWarn + GeyserJet) { into = c - GeyserWarn; return Jet.Jet; }
            into = c - GeyserWarn - GeyserJet;
            return Jet.Rest;
        }

        // Which eruption a time falls in (to hit a pawn once per jet).
        public static long GeyserCycleIndex(int order, double time) => (long)Math.Floor((time - order * GeyserStep) / GeyserCycle);

        // ------------------------------------------------------------------ robot arms

        // Degrees from hanging straight down, + towards the robot's own (north) side.
        // R680 (the 6 vs 6 test: obstacles too easy, their rounds too far apart): a swing every 4.5 s (was 6). The
        // wind-up that warns of it and the sweep itself are as long as they were (a faster hand would bat pawns as the
        // boats did, R531); the hold over the water (0.75 -> 0.5 s), the way back (1.8 -> 1.5 s) and above all the
        // rest (1.6 -> 0.65 s) are shorter.
        public const double RobotCycle = 4.5, RobotRest = 60, RobotWind = 82, RobotDown = -75;
        public const double WindUntil = 1.0, SweepUntil = 1.85, HoldUntil = 2.35, BackUntil = 3.85;

        public enum Swing { Rest, Wind, Sweep, Hold, Back }

        public static Swing RobotPhase(double time, out double into)
        {
            double c = time % RobotCycle;
            if (c < 0) c += RobotCycle;
            if (c < WindUntil) { into = c; return Swing.Wind; }
            if (c < SweepUntil) { into = c - WindUntil; return Swing.Sweep; }
            if (c < HoldUntil) { into = c - SweepUntil; return Swing.Hold; }
            if (c < BackUntil) { into = c - HoldUntil; return Swing.Back; }
            into = c - BackUntil;
            return Swing.Rest;
        }

        public static double RobotAngle(double time)
        {
            double into;
            switch (RobotPhase(time, out into))
            {
                case Swing.Wind: return RobotRest + (RobotWind - RobotRest) * Smooth(into / WindUntil);
                case Swing.Sweep:
                    double u = into / (SweepUntil - WindUntil);
                    return RobotWind + (RobotDown - RobotWind) * u * u;
                case Swing.Hold: return RobotDown;
                case Swing.Back: return RobotDown + (RobotRest - RobotDown) * Smooth(into / (BackUntil - HoldUntil));
                default: return RobotRest;
            }
        }

        // Which swing a time falls in (to hit a pawn once per pass).
        public static long RobotCycleIndex(double time) => (long)Math.Floor(time / RobotCycle);

        static double Smooth(double t)
        {
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            return t * t * (3 - 2 * t);
        }
    }
}

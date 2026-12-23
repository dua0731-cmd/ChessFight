using System;

namespace ChessFight.Network
{
    // ⑥ The censers (향로 요람, R1131 v5, 12-24): the chapel's last course. The user on v4's two lines of swinging plates: "난이도가 너무 쉬워.
    // 그리고 향로의 모습인지도 잘 모르겠어"; of what was proposed (3.14) they chose Newton's cradle ("권장안으로 지어"). Over the
    // crossing's depth CenserCount great censers hang in a row, touching, along the way from the east gallery to the altar's foot.
    // The one at one end swings out; when it comes back and strikes the row, the one at the other end flies out: a blow every
    // BlowEvery.
    //   One leaps from the gallery onto the first one when it has come over, rides in on it, crosses the row, and rides the last
    //   one out to the altar's foot. At a blow the rims flash red for a moment: whoever has his feet on one of them then is
    //   thrown off to the side - one has to be in the air. Only the one that flies out takes along who stands on it: the last
    //   one's rim is green as long as it is the next to go. The row between them is too long for one beat.
    //   Pendulums on the shared clock and the round's seed: nothing is sent.
    public static partial class RoyalChapelRules
    {
        // The way over: from the east gallery's edge, BridgeHalf either side, to the altar's foot. BridgeFrame: s along it, d to its
        // right; the censers hang over d 0.
        public const double BridgeX0 = .5, BridgeZ0 = 87, BridgeX1 = -12, BridgeZ1 = 117, BridgeHalf = 3.4;
        public static readonly Turned BridgeFrame = new Turned(BridgeX0, BridgeZ0, Math.Atan2(BridgeX1 - BridgeX0, BridgeZ1 - BridgeZ0) * Rad);
        public static double BridgeRun => Math.Sqrt((BridgeX1 - BridgeX0) * (BridgeX1 - BridgeX0) + (BridgeZ1 - BridgeZ0) * (BridgeZ1 - BridgeZ0));
        public static double BridgeYaw => BridgeFrame.Yaw;

        // A censer: a round bowl CenserR wide either side, on it a round plate PlateR wide, PlateDeep down, a chain ChainLong up to
        // the beam. Before and behind it the plate has a lip, LipHalf either side of the middle, out to the bowl's edge: where two
        // censers knock together their lips meet, and one walks from plate to plate over no hole (12-24: bots stuck fast between
        // two round plates and slipped through). The two at the ends swing out until SwingNear is left between their lip and the
        // ledge.
        public const int CenserCount = 7;
        public const double CenserR = 1.5, PlateR = 1.4, LipHalf = .8, PlateDeep = .6, ChainLong = 12, SwingNear = .6;
        public static double SwingOut => (BridgeRun - 2 * CenserR * CenserCount) / 2 - SwingNear;
        public static double SwingAngle => Math.Asin(SwingOut / ChainLong) * Rad;
        public static double SwingRise => ChainLong * (1 - Cos(SwingAngle));
        // A whole beat: the pendulum's own, there and back at one end, then at the other.
        public const double CradlePeriod = 7.04, BlowEvery = CradlePeriod / 2;
        // The plates at rest: each CensersStep higher than the one before, so that the first comes over a little above the gallery and the
        // last a little below the altar's foot. The bowls lean with their chains by CenserLean of the chain's angle: enough to see
        // them swing, little enough to stand on.
        public const double CenserLow0 = 6.5, CenserStep = .13, CenserLean = .3;
        const int CradleSalt = 0x5CA;

        public static double CenserMid(int i) => BridgeRun / 2 + (i - (CenserCount - 1) * .5) * 2 * CenserR;
        public static double CenserLow(int i) => CenserLow0 + i * CenserStep;
        public static double PivotY(int i) => CenserLow(i) + ChainLong;

        // Where in its beat the cradle is, 0 .. 1. At 0 the first censer strikes and the last flies out; at a half the last one strikes and
        // the first flies out.
        public static double CradleBeat(double t, int seed) => Wrap(t / CradlePeriod + Share(seed, CradleSalt, 0), 1);

        // How far a censer hangs out of the plumb, degrees, towards the altar +.
        public static double CenserAngle(double beat, int i)
        {
            if (i == 0) return beat < .5 ? 0 : -SwingAngle * Math.Sin(2 * Math.PI * (beat - .5));
            if (i == CenserCount - 1) return beat < .5 ? SwingAngle * Math.Sin(2 * Math.PI * beat) : 0;
            return 0;
        }

        // Its plate's middle along the way, the plate's top there, and how far the plate leans (degrees, its altar side up +).
        public static void CenserAt(double t, int seed, int i, out double s, out double top, out double lean)
        {
            double angle = CenserAngle(CradleBeat(t, seed), i);
            s = CenserMid(i) + ChainLong * Sin(angle);
            top = CenserLow(i) + ChainLong * (1 - Cos(angle));
            lean = angle * CenserLean;
        }

        // How fast an end censer comes in, m/s.
        public static double BlowSpeed => SwingAngle / Rad * ChainLong * 2 * Math.PI / CradlePeriod;

        // ------------------------------------------------------------------ the blows

        // Blows since the clock's 0, seconds since the last one and until the next, and which end strikes in it (0: the first).
        public static long BlowNumber(double t, int seed) => (long)Math.Floor((t / CradlePeriod + Share(seed, CradleSalt, 0)) * 2 + 1e-7);
        public static double BlowSince(double t, int seed) => Wrap(CradleBeat(t, seed), .5) * CradlePeriod;
        public static double BlowUntil(double t, int seed) => BlowEvery - BlowSince(t, seed);
        public static int BlowEnd(long number) => (int)(((number % 2) + 2) % 2);
        // Where it strikes, along the way.
        public static double BlowAt(int end) => (CenserMid(end == 0 ? 0 : CenserCount - 2) + CenserMid(end == 0 ? 1 : CenserCount - 1)) / 2;

        // The plates' rims blink BlowWarn before a blow and stay red for BlowRed from it. Whoever has his feet on a censer from BlowGrace
        // after the blow until they go out is thrown: BlowSide m/s to the side he stands on, BlowUp up, no knockdown. FeetOff: hips
        // this much over the plate are in the air. A jump begun with the beat - from .3 s before the blow to .1 s after it - clears
        // it; whoever only hops on and on comes down in the red every other time.
        public const double BlowWarn = .9, BlowRed = .35, BlowGrace = .15, BlowSide = 3.8, BlowUp = 3.4, FeetOff = .42;

        // The censer a blow sends flying, and with it whoever stands on it: the last one, then the first.
        public static int BlowOut(long number) => BlowEnd(number) == 0 ? CenserCount - 1 : 0;

        // What censer i's rim says: Warn (blinking) before a blow and Stop (red) as it strikes, but for the one that flies out then. The
        // last one is the way on: Go (green) from when it has come to rest until it is farthest out. The first one goes back to the
        // gallery: it says nothing.
        public static Cue BlowCue(double t, int seed, int i)
        {
            double beat = CradleBeat(t, seed), over = BlowRed / CradlePeriod;
            if (i == CenserCount - 1 && (beat < .25 || beat >= .5 + over)) return Cue.Go;
            if (i == 0 && beat >= over && beat < .5 + over) return Cue.Off;
            return BlowSince(t, seed) < BlowRed ? Cue.Stop : BlowUntil(t, seed) <= BlowWarn ? Cue.Warn : Cue.Off;
        }

        // Under the whole way over, this far to either side, whoever has fallen this low goes back at once: over the heads of who jumps
        // on the nave's floor, under the bowls' feet.
        public const double CenserKillHalf = 7, CenserKillY0 = .5, CenserKillY1 = 2.5;

        // ------------------------------------------------------------------ getting on and off

        // From the gallery's edge to the first one's lip, from the last one's to the altar's foot.
        public static double GapIn(double t, int seed)
        {
            CenserAt(t, seed, 0, out double s, out _, out _);
            return s - CenserR;
        }

        public static double GapOut(double t, int seed)
        {
            CenserAt(t, seed, CenserCount - 1, out double s, out _, out _);
            return BridgeRun - s - CenserR;
        }

        // The censer whose plate or lips a point of the way lies over, or -1.
        public static int CenserUnder(double t, int seed, double s, double d)
        {
            for (int i = 0; i < CenserCount; i++)
            {
                CenserAt(t, seed, i, out double mid, out _, out _);
                if ((s - mid) * (s - mid) + d * d <= PlateR * PlateR || Math.Abs(d) <= LipHalf && Math.Abs(s - mid) <= CenserR) return i;
            }
            return -1;
        }

        // A section point on the way over: s along it, d to its right.
        public static void OnBridge(double x, double z, out double s, out double d) => BridgeFrame.From(x, z, out d, out s);
    }
}

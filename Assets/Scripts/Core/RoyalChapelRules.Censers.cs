using System;

namespace ChessFight.Network
{
    // ⑥ The censers (향로 공중그네, R1131 v4, 12-23): the chapel's last course, in place of the bell bridge ("그냥 예배당 코스의
    // 마지막에 냅두기에 너무 코스가 재미가 없어"; proposal 3.13, "그렇게 지어보고"). Over the crossing's depth, from the east gallery to
    // the altar's foot, great censers swing on long chains along the way, as the botafumeiro does: LineCount lines side by side,
    // CenserCount in each, neighbours in opposite beat. Where two come together, at the ends of their swings, one leaps over.
    // The two lines swing half a beat apart, so there is always one coming in; and a line can be changed as they pass.
    //   A pendulum on the shared clock: nothing is sent. The plate stays level.
    public static partial class RoyalChapelRules
    {
        // The way over: from the east gallery's edge, BridgeHalf either side, to the altar's foot. BridgeFrame: s along it, d to its
        // right.
        public const double BridgeX0 = .5, BridgeZ0 = 87, BridgeX1 = -12, BridgeZ1 = 117, BridgeHalf = 3.4;
        public static readonly Turned BridgeFrame = new Turned(BridgeX0, BridgeZ0, Math.Atan2(BridgeX1 - BridgeX0, BridgeZ1 - BridgeZ0) * Rad);
        public static double BridgeRun => Math.Sqrt((BridgeX1 - BridgeX0) * (BridgeX1 - BridgeX0) + (BridgeZ1 - BridgeZ0) * (BridgeZ1 - BridgeZ0));
        public static double BridgeYaw => BridgeFrame.Yaw;

        // A censer: its plate PlateR round, PlateDeep down to its bowl, on a chain ChainLong; it swings SwingHalf either way in
        // SwingPeriod for a whole beat (the pendulum's own: 2 pi sqrt(14 / 9.81) = 7.5 s).
        public const int LineCount = 2, CenserCount = 3;
        public static readonly double[] LineD = { -1.9, 1.9 };
        public const double PlateR = 1.4, PlateDeep = .5, ChainLong = 14, SwingHalf = 3.5, SwingPeriod = 7.5;
        const int SwingSalt = 0x5CA;

        // Between a plate at the end of its swing and the next one (or the ledge) as near as they come.
        public static double SwingGap => (BridgeRun - CenserCount * 2 * (SwingHalf + PlateR)) / (CenserCount + 1);
        public static double CenserMid(int i) => (i + 1) * SwingGap + (2 * i + 1) * (SwingHalf + PlateR);
        // At the end of its swing a plate is this much over its lowest.
        public static double SwingRise => ChainLong - Math.Sqrt(ChainLong * ChainLong - SwingHalf * SwingHalf);
        // The leaps are of one height each: four of them from the gallery up to the altar's foot.
        public static double LeapRise => (AltarY - GalleryY) / (CenserCount + 1);
        public static double CenserLow(int i) => GalleryY + (i + 1) * LeapRise - SwingRise;
        public static double PivotY(int i) => CenserLow(i) + ChainLong;

        // Where in its beat it is, 0 .. 1; 0: at the near end of its swing.
        public static double CenserBeat(double t, int seed, int line, int i) => Wrap(t / SwingPeriod % 1 + Share(seed, SwingSalt, 0) + .5 * ((line + i) & 1), 1);

        // Its middle's way from its lowest place (along s), and its plate's top.
        public static double CenserSwing(double beat) => -SwingHalf * Math.Cos(2 * Math.PI * beat);
        public static double CenserSpeed(double beat) => 2 * Math.PI * SwingHalf / SwingPeriod * Math.Sin(2 * Math.PI * beat);
        public static void CenserAt(double t, int seed, int line, int i, out double s, out double top)
        {
            double off = CenserSwing(CenserBeat(t, seed, line, i));
            s = CenserMid(i) + off;
            top = CenserLow(i) + ChainLong - Math.Sqrt(ChainLong * ChainLong - off * off);
        }

        // Between the plate i - 1 of a line and its plate i, edge to edge (0: from the gallery; CenserCount: to the altar's foot).
        public static double LeapGap(double t, int seed, int line, int i)
        {
            double from = 0, to = BridgeRun;
            if (i > 0) { CenserAt(t, seed, line, i - 1, out from, out _); from += PlateR; }
            if (i < CenserCount) { CenserAt(t, seed, line, i, out to, out _); to -= PlateR; }
            return to - from;
        }

        // A section point on the way over: s along it, d to its right.
        public static void OnBridge(double x, double z, out double s, out double d) => BridgeFrame.From(x, z, out d, out s);
    }
}

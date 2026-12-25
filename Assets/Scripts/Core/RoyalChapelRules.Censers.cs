using System;

namespace ChessFight.Network
{
    // ⑥ The swinging censers (흔들리는 향로, R1186 v8, 12-25): the chapel's last course. Three makes of it so far:
    //   v4 (12-23)  two lines of plates swinging along the way. The user: "난이도가 너무 쉬워. 그리고 향로의 모습인지도 잘 모르겠어".
    //   v5 (12-24)  Newton's cradle: seven bowls in a row, a blow every three and a half seconds that threw whoever had his feet down.
    //   v8          having played that: "7개의 향로가 전부 다 좌우로 왔다 갔다 움직이면서 그 향로들이 크로스 되는 순간에 플레이어들이 타이밍에
    //               맞춰서 점프를 잘 뛰어서 넘어가는 방식" (their words and the plan: PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3.16).
    // Over the crossing's depth CenserCount great censers hang in a row from the east gallery to the altar's foot, each swinging square
    // to the way, from side to side, on its own time: each a quarter of a beat behind the one before, so that neighbours draw level
    // one pair after the other, MeetEvery apart and one further towards the altar each time. Who goes with that crosses without
    // stopping, from side to side; who misses his moment waits half a beat. At the ends of its swing a bowl leans with its chain, and
    // whoever only stands there slides.
    //   Pendulums on the shared clock and the round's seed: nothing is sent.
    public static partial class RoyalChapelRules
    {
        // The way over: from the east gallery's edge, BridgeHalf either side, to the altar's foot. BridgeFrame: s along it, d to its
        // right; the censers hang over d 0. A ledge reaches out over the depth at either end, CenserLedge long, as wide as the swing
        // (LedgeLeft .. LedgeRight), so that the first and the last bowl are a leap away wherever they are.
        public const double BridgeX0 = .5, BridgeZ0 = 92.7, BridgeX1 = -12, BridgeZ1 = 122.7, BridgeHalf = 3.4, CenserLedge = 3.25, LedgeLeft = -BridgeHalf, LedgeRight = 4;
        public static readonly Turned BridgeFrame = new Turned(BridgeX0, BridgeZ0, Math.Atan2(BridgeX1 - BridgeX0, BridgeZ1 - BridgeZ0) * Rad);
        public static double BridgeRun => Math.Sqrt((BridgeX1 - BridgeX0) * (BridgeX1 - BridgeX0) + (BridgeZ1 - BridgeZ0) * (BridgeZ1 - BridgeZ0));
        public static double BridgeYaw => BridgeFrame.Yaw;

        // A censer: a round bowl CenserR wide either side, on it a round plate PlateR wide, PlateDeep down, a chain ChainLong up to
        // the beam. CenserPitch from one to the next: .7 m between two plates that are level.
        public const int CenserCount = 7;
        public const double CenserR = 1.5, PlateR = 1.4, PlateDeep = .6, CenserPitch = 3.5;
        // There and back, a pendulum's own time on that chain; how far to either side the first one swings and the last one; how far
        // round (degrees) each is behind the one before.
        public const double SwingPeriod = 6, SwingFirst = 2, SwingLast = 2.6, SwingLag = 270;
        public const double ChainLong = Gravity * SwingPeriod * SwingPeriod / (4 * Math.PI * Math.PI);
        // The plates hanging straight down: the first a little under the gallery, each CenserStep higher than the one before, the last
        // under the altar's foot.
        public const double CenserLow0 = 7.2, CenserStep = .2;
        const int CenserSalt = 0x5CA;

        public static double CenserMid(int i) => BridgeRun / 2 + (i - (CenserCount - 1) * .5) * CenserPitch;
        public static double CenserLow(int i) => CenserLow0 + i * CenserStep;
        public static double PivotY(int i) => CenserLow(i) + ChainLong;
        public static double CenserSwing(int i) => SwingFirst + (SwingLast - SwingFirst) * i / (CenserCount - 1);

        // How far round its swing a censer is, degrees: 0 through the middle to the right, 90 at its right end.
        public static double CenserTurn(double t, int seed, int i) => Wrap(Wrap(t / SwingPeriod + Share(seed, CenserSalt, 0), 1) * 360 - SwingLag * i, 360);

        // How far to the right of the way it is, and how fast it goes there.
        public static double CenserAcross(double t, int seed, int i) => CenserSwing(i) * Sin(CenserTurn(t, seed, i));
        public static double CenserSpeed(double t, int seed, int i) => CenserSwing(i) * Cos(CenserTurn(t, seed, i)) * 2 * Math.PI / SwingPeriod;

        // Its plate's middle to the right of the way, the plate's top there, and how far it leans with its chain (degrees, its right side
        // up +).
        public static void CenserAt(double t, int seed, int i, out double d, out double top, out double lean)
        {
            d = CenserAcross(t, seed, i);
            double sin = d / ChainLong;
            top = CenserLow(i) + ChainLong * (1 - Math.Sqrt(1 - sin * sin));
            lean = Math.Asin(sin) * Rad;
        }

        // How fast whoever stands on a plate leaning `lean` slides down it, m/s, towards its low side (its right side with -): nothing
        // under SlideFrom, SlideSpeed at SlideAll.
        public const double SlideFrom = 6, SlideAll = 15, SlideSpeed = 1;
        public static double CenserSlide(double lean) => (lean > 0 ? -1 : 1) * SlideSpeed * Clamp01((Math.Abs(lean) - SlideFrom) / (SlideAll - SlideFrom));

        // ------------------------------------------------------------------ the crossings

        // Pair k: censers k and k + 1 (0 .. CenserCount - 2). They draw level twice in a swing, on the right and on the left by turns;
        // the next pair MeetEvery after.
        public const double MeetEvery = (SwingLag - 180) / 360 * SwingPeriod;

        // How far round censer k is as they do (the second time 180 on).
        static double MeetTurn(int k) => Math.Atan2(CenserSwing(k + 1) * -Sin(SwingLag), CenserSwing(k) - CenserSwing(k + 1) * Cos(SwingLag)) * Rad;

        // Seconds since pair k last drew level, and until it does again.
        public static double MeetSince(double t, int seed, int k) => Wrap(CenserTurn(t, seed, k) - MeetTurn(k), 180) / 360 * SwingPeriod;
        public static double MeetUntil(double t, int seed, int k) => SwingPeriod / 2 - MeetSince(t, seed, k);
        public static long MeetNumber(double t, int seed, int k) => (long)Math.Floor((t / SwingPeriod + Share(seed, CenserSalt, 0) - (SwingLag * k + MeetTurn(k)) / 360) * 2 + 1e-7);

        // Whether a leap of `reach` (edge to edge) from the middle of censer k straight on at t comes down on the next one: who leaps
        // keeps his bowl's speed and is `air` seconds in the air.
        public static bool CenserLeap(double t, int seed, int k, double reach, double air = JumpSeconds)
        {
            double miss = CenserAcross(t + air, seed, k + 1) - CenserAcross(t, seed, k) - CenserSpeed(t, seed, k) * air;
            return Math.Sqrt(miss * miss + CenserPitch * CenserPitch) - (PlateR - .1) - (PlateR - .25) <= reach;
        }

        // Under the whole way over, this far to either side, whoever has fallen this low goes back at once: over the heads of who jumps
        // on the nave's floor, under the bowls' feet.
        public const double CenserKillHalf = 7, CenserKillY0 = .5, CenserKillY1 = 2.5;

        // ------------------------------------------------------------------ getting on and off

        // From the ledge's edge before the gallery to the first plate, and from the last one to the altar's ledge: the same at any time.
        public static double GapOn => CenserMid(0) - PlateR - CenserLedge;
        public static double GapOff => BridgeRun - CenserLedge - CenserMid(CenserCount - 1) - PlateR;

        // The censer whose plate a point of the way lies over, or -1.
        public static int CenserUnder(double t, int seed, double s, double d)
        {
            for (int i = 0; i < CenserCount; i++)
            {
                double ds = s - CenserMid(i), dd = d - CenserAcross(t, seed, i);
                if (ds * ds + dd * dd <= PlateR * PlateR) return i;
            }
            return -1;
        }

        // A section point on the way over: s along it, d to its right.
        public static void OnBridge(double x, double z, out double s, out double d) => BridgeFrame.From(x, z, out d, out s);
    }
}

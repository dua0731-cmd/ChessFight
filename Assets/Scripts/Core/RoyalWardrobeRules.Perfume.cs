using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's perfume (R1062; the user, 12-14: "예복 걸이 구간에서 걸이 마다 양 옆에서 ... 유저를 방해하는
    // 요소 ... 유저는 해당 방해를 받으면 떨어지고, 매달려 있는 옷의 뒷편으로 이동하면 그 장애물의 방해를 회피", and "거대한
    // 메이드 '폰'들이 향수를 뿌리면서 옷을 관리해주는 모습"): beside each robe rail, east and west, a giant maid holds a
    // scent bottle with a squeeze bulb up to the robes going by and perfumes them in puffs. Whoever a puff finds on a robe -
    // on its outer face, on an edge, on its top - lets go and is blown in toward the rail's middle, and falls. Behind a robe
    // (on its inner face, the robe between the bottle and the pawn) it finds nobody: a pawn goes round the robe's edge to
    // hide, and back, or up over the top, when the puff is over. A lamp on each bottle blinks before a puff.
    //   sides   -1 the west maid, +1 the east one. A rail's robes go up past the maid on the side RailSense names and come
    //           down past the other.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the bottles

        // A bottle's nozzle lies NozzleX from the hall's middle line, level with the rail's middle and as high as the middle
        // of a robe that hangs at the rail's side point there. Its scent fills the rail's line SprayHalf degrees either side
        // of that point, from SprayIn inside the line out to the nozzle, from SprayUnder under the hems there to SprayOver
        // over the head of a pawn that stands on a robe's top.
        public const double NozzleX = 10.8, SprayHalf = 17, SprayIn = 1.4, SprayUnder = 0.5, SprayOver = 0.4;
        // A puff lasts SprayLong[rail] of every SprayPeriod[rail]; the west bottle's come SprayLag[rail] after the clock's
        // period begins and the east one's half a period after that: never both at once. The lamp blinks SprayWarn before.
        public static readonly double[] SprayPeriod = { 5.0, 3.6 }, SprayLong = { 1.0, 1.4 }, SprayLag = { 0.6, 1.9 };
        public const double SprayWarn = 0.8;
        // Whoever it finds lets go, is blown toward the rail's middle at SprayPush (and up at SprayLift) and lies SprayDown.
        public const double SprayPush = 3.2, SprayLift = 0.8, SprayDown = 0.7;
        // Behind a robe: within ShieldSide of the robe's sides, no farther from the rail's middle than ShieldOut beyond the
        // robe's inner face, and no higher than its top.
        public const double ShieldSide = 0.1, ShieldOut = 0.12;

        // The side a rail's robes go up on.
        public static int RailUpSide(int rail) => RailSense[rail];

        // Degrees round a rail (from its south point the way it turns) of the point nearest the maid on `side`.
        public static double SprayDegrees(int rail, int side) => side == RailSense[rail] ? 90 : 270;

        public static double NozzleY(int rail) => Hem(rail, 90) + RobeTall / 2;

        // Seconds into bottle (rail, side)'s period.
        static double SprayTau(int rail, int side, double t) =>
            Wrap(t - SprayLag[rail] - (side > 0 ? SprayPeriod[rail] / 2 : 0), SprayPeriod[rail]);

        public static bool SprayOn(int rail, int side, double t) => SprayTau(rail, side, t) < SprayLong[rail];

        // Seconds until its next puff begins (0 while one lasts).
        public static double SprayWait(int rail, int side, double t)
        {
            double tau = SprayTau(rail, side, t);
            return tau < SprayLong[rail] ? 0 : SprayPeriod[rail] - tau;
        }

        // How far a puff has come out (0..1): out in the first SprayGrow of it, gone in the last.
        public const double SprayGrow = 0.2;
        public static double SprayShare(int rail, int side, double t)
        {
            double tau = SprayTau(rail, side, t), len = SprayLong[rail];
            if (tau >= len) return 0;
            return Math.Min(1.0, Math.Min(tau, len - tau) / SprayGrow);
        }

        // The bulb in the maid's hand: squeezed (1) while a puff lasts, drawn in over SprayWarn before it.
        public static double BulbSqueeze(int rail, int side, double t)
        {
            double tau = SprayTau(rail, side, t), len = SprayLong[rail], period = SprayPeriod[rail];
            if (tau < len) return 1;
            if (tau > period - SprayWarn) return Smooth((tau - (period - SprayWarn)) / SprayWarn) * 0.6;
            return Math.Max(0.0, 1 - (tau - len) / 0.3);
        }

        public static Cue SprayCue(int rail, int side, double t)
        {
            double tau = SprayTau(rail, side, t);
            if (tau < SprayLong[rail]) return Cue.Stop;
            return tau >= SprayPeriod[rail] - SprayWarn ? Cue.Warn : Cue.Off;
        }

        // ------------------------------------------------------------------ whom it finds

        // A section point about a rail: degrees round it from its south point the way it turns, and how far from its middle.
        public static double RailDegrees(int rail, double x, double z) =>
            Wrap(Math.Atan2(RailSense[rail] * x, RailZ(rail) - z) * 180.0 / Math.PI, 360);
        public static double RailOut(int rail, double x, double z)
        {
            double dz = z - RailZ(rail);
            return Math.Sqrt(x * x + dz * dz);
        }

        // Whether a point (a pawn's hips) lies in the scent of bottle (rail, side), a puff or none.
        public static bool InSpray(int rail, int side, double x, double y, double z)
        {
            if (side * x <= 0) return false;
            double deg = RailDegrees(rail, x, z), off = Math.Abs(Wrap(deg - SprayDegrees(rail, side) + 180, 360) - 180), outFrom = RailOut(rail, x, z);
            if (off > SprayHalf || outFrom < RailRadius - SprayIn || Math.Abs(x) > NozzleX) return false;
            double hem = Hem(rail, deg);
            return y >= hem - SprayUnder && y <= hem + RobeTall + PawnTall + SprayOver;
        }

        // Whether a point lies behind one of a rail's robes at `t`, seen from outside the rail: the robe is between.
        public static bool BehindRobe(int rail, double x, double y, double z, double t, int seed)
        {
            double deg = RailDegrees(rail, x, z), outFrom = RailOut(rail, x, z);
            if (outFrom > RailRadius - RobeThick / 2 + ShieldOut) return false;
            for (int k = 0; k < RobeCount; k++)
            {
                if (RobeEmpty(rail, k, seed)) continue;
                double a = RobeAngle(rail, k, t), off = (Wrap(deg - a + 180, 360) - 180) * Math.PI / 180.0;
                if (Math.Abs(off) > 0.5 || Math.Abs(outFrom * Math.Sin(off)) > RobeWide / 2 + ShieldSide) continue;
                double hem = Hem(rail, a);
                if (y >= hem - 0.2 && y <= hem + RobeTall) return true;
            }
            return false;
        }

        // Whether bottle (rail, side)'s puff finds a pawn whose hips are at the point at `t`.
        public static bool SprayFinds(int rail, int side, double x, double y, double z, double t, int seed) =>
            SprayOn(rail, side, t) && InSpray(rail, side, x, y, z) && !BehindRobe(rail, x, y, z, t, seed);

        // When robe k of a rail next comes into bottle `side`'s scent after `t`, and when it leaves it.
        public static double RobeIntoSpray(int rail, int k, int side, double t, out double leaves)
        {
            double a = RobeAngle(rail, k, t), rate = 360.0 / RailTurn[rail], from = SprayDegrees(rail, side) - SprayHalf;
            double wait = Wrap(from - a, 360) / rate;
            // In it already: it came in a while ago.
            if (Wrap(a - from, 360) < 2 * SprayHalf) wait = -Wrap(a - from, 360) / rate;
            leaves = t + wait + 2 * SprayHalf / rate;
            return t + wait;
        }

        // Whether bottle `side` puffs at some moment between `from` and `to`.
        public static bool SpraysWithin(int rail, int side, double from, double to)
        {
            if (to - from >= SprayPeriod[rail] - SprayLong[rail]) return true;
            double tau = SprayTau(rail, side, from);
            return tau < SprayLong[rail] || tau + (to - from) >= SprayPeriod[rail];
        }
    }
}

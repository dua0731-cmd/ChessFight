using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's landing, its robe rails and its gate (R1057, the user's plan of 12-11, design §28): both lanes of
    // chests come out on the landing; over the tailor's shears (R1060, Shears.cs) lies the cutting table; from it a round
    // rail of turning robes, a rest platform, and the same twice more, every
    // rail a storey up and different - the first slow and full, the second turning the other way with two hangers empty, the
    // third faster with three - and the gate on the last platform. A robe is the only way up; under a rail there is nothing,
    // and whoever falls comes back to the last platform.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the landing and the rest platforms

        // The landing (z LandZ0..LandZ1, LandHalf either side) is where both lanes end. The rails' floor 0 is the cutting table
        // beyond the shears (TableZ0..TableZ1, TableHalf either side: Shears.cs), floors 1..RailCount the rest platforms
        // (RestHalf either side), each RailClimb over the one before; the last runs on to the gate. From each edge toward a
        // rail a tongue (TongueHalf either side) reaches in under the robes, to TongueIn from the rail's middle.
        public const double LandZ0 = 60.5, LandZ1 = 65.5, LandHalf = 11, RestHalf = 8, RestDeep = 6, RailClimb = 3.2, TongueHalf = 3, TongueIn = 5;
        public const int RailCount = 3;
        // A rail's middle lies RailReach from the edges of the floors either side of it.
        public const double RailRadius = 6, RailReach = 7.4, RailStride = 2 * RailReach + RestDeep, LastRestDeep = 6.6;
        public const double HallZ1 = TableZ1 + RailStride * (RailCount - 1) + 2 * RailReach + LastRestDeep;

        public static double RestY(int floor) => ChestY + RailClimb * floor;
        public static double RestZ0(int floor) => floor == 0 ? TableZ0 : TableZ1 + RailStride * (floor - 1) + 2 * RailReach;
        public static double RestZ1(int floor) => floor == 0 ? TableZ1 : floor == RailCount ? HallZ1 : RestZ0(floor) + RestDeep;
        public static double RestWide(int floor) => floor == 0 ? TableHalf : RestHalf;
        public static double RailZ(int rail) => TableZ1 + RailReach + RailStride * rail;

        // ------------------------------------------------------------------ the robe rails

        // RobeCount robes a rail, RobeWide by RobeTall by RobeThick, one turn in RailTurn[rail], the way RailSense[rail]
        // (1: from the south point east about to the north point; -1: west about). Angles are measured from a rail's south
        // point the way it turns: 0 over the lower floor's tongue, 180 over the upper one's. A robe's hem hangs HemOver over
        // the lower floor as far as HemRise, climbs to HemOver over the upper floor by HemTop and stays there to HemFall; on
        // the way home it comes down again, until HemHome.
        public static readonly double[] RailTurn = { 14, 13, 12 };
        public static readonly int[] RailSense = { 1, -1, 1 }, RailEmpties = { 0, 2, 3 };
        public const int RobeCount = 8;
        public const double RobeWide = 1.6, RobeTall = 3.2, RobeThick = 0.3, HemOver = 0.5, HemRise = 25, HemTop = 140, HemFall = 220, HemHome = 335;
        // A robe is climbed on its outer face only (its inner face is lined), and its top carries on ShelfIn toward the
        // rail's middle as the hanger's shelf: whoever climbs over the top stands there and rides. The rail's bar runs
        // RailRise over the robes' tops: over the head of a pawn that stands on a shelf.
        public const double ShelfIn = 0.7, ShelfThick = 0.1, RailRise = 1.55;
        const int SaltHangers = 301;

        // A point of a rail's line `degrees` from its south point.
        public static double RailPointX(int rail, double degrees) => RailSense[rail] * RailRadius * Math.Sin(degrees * Math.PI / 180.0);
        public static double RailPointZ(int rail, double degrees) => RailZ(rail) - RailRadius * Math.Cos(degrees * Math.PI / 180.0);
        // The way a robe there faces: out from the rail's middle (degrees from +z toward +x).
        public static double RailYaw(int rail, double degrees) => 180 - RailSense[rail] * degrees;

        // The height of a robe's hem `degrees` from its rail's south point.
        public static double Hem(int rail, double degrees)
        {
            double a = Wrap(degrees, 360), low = RestY(rail) + HemOver, high = RestY(rail + 1) + HemOver;
            if (a <= HemRise || a >= HemHome) return low;
            if (a < HemTop) return low + (high - low) * (a - HemRise) / (HemTop - HemRise);
            if (a <= HemFall) return high;
            return high + (low - high) * (a - HemFall) / (HemHome - HemFall);
        }

        // Where robe k of a rail is: degrees from its south point (0..360).
        public static double RobeAngle(int rail, int k, double t) => Wrap(360.0 * (k / (double)RobeCount + t / RailTurn[rail] % 1.0), 360);

        // How fast a robe goes by (m/s).
        public static double RobeSpeed(int rail) => 2 * Math.PI * RailRadius / RailTurn[rail];

        // RailEmpties[rail] hangers of a rail carry no robe, by the seed; never two side by side.
        public static bool RobeEmpty(int rail, int k, int seed)
        {
            int count = RailEmpties[rail];
            if (count == 0) return false;
            int first = (int)(Mix(seed, SaltHangers, rail) % RobeCount);
            for (int i = 0; i < count; i++)
                if (k == (first + i * RobeCount / count) % RobeCount) return true;
            return false;
        }

        // ------------------------------------------------------------------ the gate

        // On the last platform, the gate in the hall's north wall: GateWide wide and GateTall high, a lamp over it. The exit
        // stands in the gate, on the wall's outer face.
        public const double GateX = 0, GateWide = 6, GateTall = 8;
        public const double ExitX = GateX, ExitY = ChestY + RailClimb * RailCount, ExitZ = HallZ1;
    }
}

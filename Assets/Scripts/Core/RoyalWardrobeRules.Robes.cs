using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's landing, its robe rails and its gate (R1057, the user's plan of 12-11, design §28; two rails with
    // the ironing board between them from R1062, the user's plan of 12-14): both lanes of chests come out on the landing;
    // over the tailor's shears (R1060, Shears.cs) lies the cutting table; from it a round rail of turning robes up to the
    // ironing board (Irons.cs), and from the board's nose a second rail, turning the other way with two hangers empty, up
    // to the last platform and the gate. A robe is the only way up; under a rail there is nothing, and whoever falls comes
    // back to the floor before it. Beside each rail, east and west, a giant maid perfumes the robes as they go by
    // (Perfume.cs): whoever the scent finds lets go, and behind a robe it finds nobody.
    public static partial class RoyalWardrobeRules
    {
        // ------------------------------------------------------------------ the landing and the rails' floors

        // The landing (z LandZ0..LandZ1, LandHalf either side) is where both lanes end. The rails' floor 0 is the cutting table
        // beyond the shears (TableZ0..TableZ1, TableHalf either side: Shears.cs), floor 1 the ironing board (BoardHalf either
        // side and BoardDeep long: Irons.cs), floor RailCount the last platform (RestHalf either side), which runs on to the
        // gate; each lies RailClimb over the one before. From each edge toward a rail a tongue (TongueHalf either side)
        // reaches in under the robes: the lower floor's to TongueLow from the rail's middle - as far as the robes' inner
        // faces, so a robe is boarded from in front - and the upper floor's to TongueHigh, so whoever rode behind a robe
        // comes down on it as well.
        public const double LandZ0 = 81.0, LandZ1 = LandZ0 + 5, LandHalf = 11, RestHalf = 8, RailClimb = 4.8, TongueHalf = 3, TongueLow = 5.4, TongueHigh = 4;
        public const int RailCount = 2;
        // A rail's middle lies RailReach from the edges of the floors either side of it.
        public const double RailRadius = 6, RailReach = 7.4, LastRestDeep = 6.6;
        public const double HallZ1 = TableZ1 + 2 * RailReach + BoardDeep + 2 * RailReach + LastRestDeep;

        public static double RestY(int floor) => ChestY + RailClimb * floor;
        public static double RestZ0(int floor) => floor == 0 ? TableZ0 : floor == 1 ? TableZ1 + 2 * RailReach : BoardZ1 + 2 * RailReach;
        public static double RestZ1(int floor) => floor == 0 ? TableZ1 : floor == 1 ? BoardZ1 : HallZ1;
        public static double RestWide(int floor) => floor == 0 ? TableHalf : floor == 1 ? BoardHalf : RestHalf;
        public static double RailZ(int rail) => RestZ1(rail) + RailReach;

        // ------------------------------------------------------------------ the robe rails

        // RobeCount robes a rail, RobeWide by RobeTall by RobeThick, one turn in RailTurn[rail], the way RailSense[rail]
        // (1: from the south point east about to the north point; -1: west about). Angles are measured from a rail's south
        // point the way it turns: 0 over the lower floor's tongue, 180 over the upper one's. A robe's hem hangs HemOver over
        // the lower floor as far as HemRise, climbs to HemOver over the upper floor by HemTop and stays there to HemFall; on
        // the way home it comes down again, until HemHome.
        // (R1062: 16 and 14.5 s a turn, 14 and 13 before - from taking hold over the tongue to the maid's scent a pawn has the
        // three seconds it takes to go round a robe's edge.)
        public static readonly double[] RailTurn = { 16, 14.5 };
        public static readonly int[] RailSense = { 1, -1 }, RailEmpties = { 0, 2 };
        public const int RobeCount = 8;
        // A robe on its padded hanger is as thick as a pawn is long in the arm twice over (RobeThick): each of its four
        // faces is climbed, and a pawn goes round its edges from one to the next (R1062: behind it the perfume finds nobody).
        // Its top (CapThick of it a board nobody climbs, the hanger's shoulders) is stood on. The rail's bar runs RailRise
        // over the robes' tops: over the head of a pawn that stands there.
        // (R1062: the hem all but sweeps the floors - half a metre over them before, then 0.25 m. A pawn's hips stand 0.256 m
        // up: under a hem a hand over the floor its legs went in under the robe while the robe pushed its hips, and the bots
        // crowding the first rail's tongue were flung out of the hall, 25 to 70 m/s. Under 0.04 m nothing of a pawn gets in;
        // the robe pushes it along as a wall does. And a robe is down on the lower floor's level before any of it is over the
        // tongue and only goes up once all of it is past (HemHome and HemRise a robe's half width and more beyond the
        // tongue's sides, as HemTop and HemFall are for the upper one), so no gap opens or closes over a tongue: 25 and 335
        // before, which brought robes down onto the lower tongue's corner.)
        public const double RobeWide = 1.6, RobeTall = 3.2, RobeThick = 1.0, HemOver = 0.04, HemRise = 40, HemTop = 140, HemFall = 220, HemHome = 320;
        public const double CapThick = 0.1, RailRise = 1.55;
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

using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe's hall as a room (R1061; the user, 12-13: "맵 외곽 벽들도 왕실 옷방 컨셉에 맞는 공간처럼 전부
    // 디자인", from the concept pictures of 12-10 and 12-11): what is drawn on its walls, its ceiling and its floor is
    // pictures only (RoyalWardrobeBuilder.Hall.cs) and changes nothing of the course. Here are the few numbers of it that the
    // course has a say in and the checks read: the balcony that runs round the hall and how far the walls' dressing may
    // stand out where the course comes near.
    public static partial class RoyalWardrobeRules
    {
        // The walls are set out in bays between piers PierHalf either side of a line: BayCount bays from BayZ0 (the first
        // pier, just clear of the top gallery) to the pier in the north corners; two more, flat ones, beside the terraces.
        public const double PierHalf = 0.75, BayZ0 = 18.0;
        public const int BayCount = 16;
        public static double BayDeep => (HallZ1 - WallThick - PierHalf - BayZ0) / BayCount;
        // Bay `bay`'s south pier (bay BayCount: the north corner's; bay -1 and -2: the flat bays beside the terraces).
        public static double BayZ(int bay) => bay < -1 ? WallThick + PierHalf : BayZ0 + BayDeep * bay;

        // Under the balcony the walls' dressing stands out DressOut - but DressBesideLids beside the chests, whose lids,
        // thrown open, come within half a metre of the walls (a pier or a bay whose south line lies before the landing) -
        // and next to nothing beside the terraces, where pawns walk along the walls and the racks run to them: DressFlat, up
        // to DressFlatTop (over the head of a pawn that jumps on the top gallery).
        public const double DressOut = 0.9, DressBesideLids = 0.35, DressFlat = 0.14, DressFlatTop = TopY + PawnTall + JumpRise + 0.4;
        public static bool BesideLids(int bay) => bay >= 0 && BayZ(bay) < LandZ0;
        public static double DressUnderBalcony(int bay) => bay < 0 ? DressFlat : BesideLids(bay) ? DressBesideLids : DressOut;

        // The balcony round the hall, level with the gate and BalconyDeep out from the walls. Nothing a pawn
        // stands on is within a leap of it: BalconyReach is how far from the middle line the hips of a pawn get that leaps
        // (a sprint jump and a dive as early as a dive counts) from |x| at height y toward a wall and is down at the
        // balcony's level again - x itself if it cannot get that high.
        public const double BalconyY = ExitY, BalconyDeep = 1.3;
        public static double BalconyEdge => HallHalf - BalconyDeep;
        public static double BalconyReach(double x, double y) => Math.Abs(x) + RoyalVaultRules.JumpDiveReach(BalconyY - y, SprintSpeed, DiveEarliest);
        // Where a pawn stands highest and nearest a wall: on top of a robe of the last rail, on the rail's side.
        public static double TopRobeX => RailRadius + RobeThick / 2;
        public static double TopRobeY => RestY(RailCount) + HemOver + RobeTall;

        // The chandeliers hang down to ChandelierFoot: over the last rail's hub (RailHubTop), with room to spare.
        public const double ChandelierDrop = 5.2;
        public static double ChandelierFoot => ShellTop - ChandelierDrop;
        public static double RailHubTop => RestY(RailCount) + HemOver + RobeTall + RailRise + 1;
    }
}

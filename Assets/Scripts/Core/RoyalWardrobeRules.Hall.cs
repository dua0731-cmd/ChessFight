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
        // (R1101: the lanes 20.5 m longer, two bays more - as deep as before - and the robe chamber two bays on.)
        public const double PierHalf = 0.75, BayZ0 = 18.0;
        public const int BayCount = 18;
        public static double BayDeep => (HallZ1 - WallThick - PierHalf - BayZ0) / BayCount;
        // Bay `bay`'s south pier (bay BayCount: the north corner's; bay -1 and -2: the flat bays beside the terraces).
        public static double BayZ(int bay) => bay < -1 ? WallThick + PierHalf : BayZ0 + BayDeep * bay;

        // The robe chamber (R1062; the user, 12-14: "맵의 배경 크기를 좀 넓히고 거대한 메이드 '폰'들이 향수를 뿌리면서
        // 옷을 관리해주는 모습"): from bay WideBay's line north - past the cutting table, round both robe rails and the
        // ironing board - the hall is WideHalf either side of the middle line, and the giant maids stand in it beside the
        // rails, MaidX from the middle line, MaidTall tall, those of rail `rail` on stools MaidStool(rail) high (so each
        // holds her bottle up to her rail's robes: Perfume.cs).
        public const int WideBay = 11;
        public const double WideHalf = 24, MaidX = 17.4, MaidTall = 16;
        public static double WideZ0 => BayZ(WideBay);
        public static double HalfAt(double z) => z >= WideZ0 ? WideHalf : HallHalf;
        public static double MaidStool(int rail) => NozzleY(rail) - NozzleY(0);

        // Under the balcony the walls' dressing stands out DressOut - but DressBesideLids beside the chests, whose lids,
        // thrown open, come within half a metre of the walls (a pier or a bay whose south line lies before the landing, or
        // whose pier comes within LidClear of it: since R1101 the last chests' ends are 0.2 m from a pier) -
        // and next to nothing beside the terraces, where pawns walk along the walls and the racks run to them: DressFlat, up
        // to DressFlatTop (over the head of a pawn that jumps on the top gallery).
        public const double DressOut = 0.9, DressBesideLids = 0.35, DressFlat = 0.14, DressFlatTop = TopY + PawnTall + JumpRise + 0.4;
        public const double LidClear = 1.0;
        public static bool BesideLids(int bay) => bay >= 0 && BayZ(bay) - PierHalf < LandZ0 + LidClear;
        public static double DressUnderBalcony(int bay) => bay < 0 ? DressFlat : BesideLids(bay) ? DressBesideLids : DressOut;

        // The balcony round the hall, level with the gate and BalconyDeep out from the walls (BalconyEdge: in the nave; in
        // the robe chamber it lies as far from the chamber's walls, farther from every floor). Nothing a pawn
        // stands on is within a leap of it: BalconyReach is how far from the middle line the hips of a pawn get that leaps
        // (a sprint jump and a dive as early as a dive counts) from |x| at height y toward a wall and is down at the
        // balcony's level again - x itself if it cannot get that high.
        public const double BalconyY = ExitY, BalconyDeep = 1.3;
        public static double BalconyEdge => HallHalf - BalconyDeep;
        // In the robe chamber, where both rails stand.
        public static double ChamberBalconyEdge => WideHalf - BalconyDeep;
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

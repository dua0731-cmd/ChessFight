using System;

namespace ChessFight.Network
{
    // The Royal Chapel's layout (R1131): every floor, wall and device position, the checkpoints, the progress route and the
    // beats. What each device does over time is RoyalChapelRules.Devices.cs.
    //   The specification's coordinates are kept where they work (the screen at z 15, the organ at z 70, the book); where
    //   they do not, ours, and why, is said where the number is. North of the book the way is v2's (12-22, the user: "길을
    //   늘리고 코스도 새롭게 구성해도 되니까 ... 레벨디자인적으로 충분히 고민하고 구현해봐"): up the organ's pipes on the screen,
    //   back south along the east tribune, across the hall on bridge 1, north along the west tribune, bridge 2's three
    //   ropes, the altar - the exit (0, 17, 175).
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the shell

        // The north wall with the exit gate in it (its sill is the exit platform).
        public const double ExitX = 0, ExitY = 17, ExitZ = 175, GateHalf = 4, GateTall = 6;
        // The choir's floor under the lectern and the belfry: nobody comes down here alive (spec: decorative floor -18,
        // FallKillY -16.5). The kill volumes reach up to KillTop.
        public const double DeepY = -18, KillTop = -16.5;

        // ------------------------------------------------------------------ ⓪ the west loft and ① the confessional screen

        // The screen stands across the hall at ScreenZ (spec 15): ScreenTall, never climbed. In it three confessional drums
        // (spec: x -5, 0, +5, r 2.2, h 3.2 - set a little apart and a little wider here so a static housing fits between
        // neighbours and a half-drum holds three or four pawns): each DrumRadius, turning about its upright axis.
        public const double ScreenZ = 15, ScreenThick = .3, ScreenTall = 8;
        public const int DrumCount = 3;
        public static readonly double[] DrumX = { -5.8, 0, 5.8 };
        // The drum: a floor disc DrumFloorTop over the loft (a step), a grid wall across its middle (the confessional's
        // screen: it parts the south compartment from the north one), and a shell DrumShellThick thick standing DrumTall
        // with an opening DrumOpenHalf either side of its south and north. Outside the shell a static housing (HousingIn ..
        // HousingOut) covers its east and west, 90 +- HousingHalf degrees, so a shell turned a quarter is still a closed drum.
        public const double DrumRadius = 2.4, DrumTall = 3.2, DrumFloorTop = .1, DrumShellThick = .15, DrumGridThick = .15,
                            DrumOpenHalf = 38, HousingIn = 2.55, HousingOut = 2.75, HousingHalf = 47;
        // The cushion: whoever kneels on it (stands within it, at the back of the compartment facing the loft, against the
        // grid wall) turns the drum. CushionHalf either side of the drum's middle, CushionDeep from the grid wall.
        public const double CushionHalf = 1.2, CushionDeep = 1.0;
        // The loft: BalconyNarrowHalf either side for its first BalconyNarrowZ1 (the spec's 12 m entry), then BalconyHalf to
        // the screen; behind the screen the porch, as wide, to the chute's mouth.
        public const double BalconyNarrowZ1 = 6, BalconyNarrowHalf = 6, BalconyHalf = 9;

        // ------------------------------------------------------------------ ② the wax chute and the nave

        // The chute: from the porch at ChuteZ0 down to the nave floor at ChuteZ1, ChuteHalf either side between walls
        // ChuteSide tall. The spec's chute dropped 8 m over 20 m (21.8 degrees) and made it slippery (friction 0.04); a pawn
        // cannot stand on a floor steeper than WalkSlopeMax, and a frictionless slide would leave the bottom at about 12 m/s
        // into the crowd. Ours: 8 m over 23.5 m (18.8 degrees, still a pawn's floor), and the wax runs (WaxFlow down the
        // slope, ChapelWaxFlow), so a pawn on it slides down at its own pace plus the wax's, steers round the drips, and
        // cannot walk back up.
        public const double ChuteZ0 = 21, ChuteZ1 = 44.5, ChuteHalf = 5, ChuteSide = 1.4, WaxFlow = 3.0;
        // The nave: its floor runs the hall from the threshold to the organ (under the loft and the chute too, where nobody
        // goes); the way across it is the basin under the chute's foot (BasinHalf), then the forecourt before the organ
        // (ForecourtHalf), where the pews stand aside.
        public const double BasinHalf = 6, ForecourtZ0 = 54, ForecourtHalf = 8;

        public static double ChuteSlopeDegrees => Math.Atan2(Ground - NaveY, ChuteZ1 - ChuteZ0) * Rad;

        // The floor's height on the loft, the chute and the nave, at z.
        public static double ChuteY(double z) =>
            z <= ChuteZ0 ? Ground : z >= ChuteZ1 ? NaveY : Ground + (NaveY - Ground) * (z - ChuteZ0) / (ChuteZ1 - ChuteZ0);

        // ------------------------------------------------------------------ ③ the organ

        // The organ case's face at OrganZ (spec 70), NaveY up to the loft deck at DeckY (spec +1): 9 m, never climbed.
        // The case is solid from the choir floor to the deck as far as OrganBackZ; the deck runs on to the book. (The spec
        // also stood an 18 x 16 m organ wall at z 70, in front of its own deck; here the pipes stand as towers either side
        // of the deck, OrganHalf .. PipeOut, up to PipeTop.)
        public const double OrganZ = 70, OrganBackZ = 82, DeckY = 1, DeckHalf = 8, PipeOut = 12, PipeTop = 17;
        // The three bellows pedals in front of the case (spec: the sides 3.8 x 5.5 at x +-5.5, the middle 2.8 x 5.0), each
        // PedalLift over the nave floor.
        public const int PedalCount = 3;
        public static readonly double[] PedalX = { -5.5, 0, 5.5 }, PedalHalfX = { 1.9, 1.4, 1.9 }, PedalZ0 = { 63, 63.25, 63 }, PedalZ1 = { 68.5, 68.25, 68.5 };
        public const double PedalLift = .12;
        // Where each pedal's updraft sets its riders down on the deck (spec: the sides (+-4.5, 1, 73.5), the middle
        // (0, 1, 80.5) - 7 m further on for a pedal that fills a second slower).
        public static readonly double[] LandX = { -4.5, 0, 4.5 }, LandZ = { 73.5, 80.5, 73.5 };

        // ------------------------------------------------------------------ ④ the great book on the lectern

        // The deck goes on as the book's south page (DeckY) to the gutter at GutterZ0; the north page lies GutterRise higher
        // from GutterZ1 to BookZ1, and its platform on to PlatformZ1 (spec CP3 113), where the pipes' screen stands. The spec's gutter was 3.5 m with
        // the spine's hinge in the middle of it: a leaf hinged there cannot reach across. Ours: the leaves are hinged on the
        // south lip, and the gutter is wider than any leap (6 m and 1.2 m up; a sprint, a jump and a dive reach about 4.3).
        public const double GutterZ0 = 93, GutterZ1 = 99, NorthPageY = 2.2, BookZ1 = 108, PlatformZ1 = 114, BookHalf = 8;
        public const double SouthPageY = DeckY, GutterRise = NorthPageY - SouthPageY;
        // The two leaves (spec: 6 x 8 at x [-6.4, -0.4] and [0.4, 6.4]): lying flat on the south page up to the gutter's lip,
        // LeafLong, LeafThick thick; the clasp at each one's south end, ClaspHalf either side of its middle, ClaspLong.
        public const int LeafCount = 2;
        public static readonly double[] LeafX0 = { -6.4, .4 }, LeafX1 = { -.4, 6.4 };
        public const double LeafLong = 8, LeafThick = .15, ClaspHalf = 1.25, ClaspLong = 2;
        public static double LeafMid(int leaf) => (LeafX0[leaf] + LeafX1[leaf]) / 2;
        public static double LeafZ0 => GutterZ0 - LeafLong;
        // The hinge's axis (x across): on the gutter's south lip, at the leaf's middle height lying flat.
        public static double HingeY => SouthPageY + LeafThick / 2;

        // ------------------------------------------------------------------ ⑤ the organ's pipes on the screen (v2, 12-22)

        // The north page ends at the pulpitum, the stone screen across the hall that carries the organ (as a cathedral's
        // choir screen does). Its face is climbed in two stages: from the page (NorthPageY) to the ledge at PipeLedgeY,
        // PipeLedgeDeep deep, then from the ledge to the rood loft on its top (RoodY, its north edge RoodZ1) - each a climb a
        // rook makes in one breath (numbers.md: no more than 80 % of its 6.7 m), so nobody needs a ledge he does not get. The
        // face is PipeHalf either side (the page's width): its middle PipeLanes lanes, LaneWide each, are the organ's speaking
        // pipes (RoyalChapelRules.Devices: the tune), and the SilentWide lane at either end is plain stone - safe, one climber
        // wide. Behind the loft the organ's case rises to OrganCaseTop (its back OrganCaseZ1), and the west tower (WestTowerX0
        // .. -PipeHalf, as tall) shuts the loft's west end: the one way off the loft is east, over the east pier (PipeHalf ..
        // EastPierX1, which also ends the ledge) onto the east walkway and the east tribune.
        public const double PipeWallZ = PlatformZ1, PipeLedgeY = 7, PipeLedgeDeep = 1.6, RoodY = 12, RoodZ1 = 119.6, OrganCaseZ1 = 120.6, OrganCaseTop = 24,
                            PipeHalf = BookHalf, SilentWide = 1.5, WestTowerX0 = -13, EastPierX1 = 9;
        public const int PipeLanes = 5, PipeStages = 2;
        public static double PipeWallZ2 => PipeWallZ + PipeLedgeDeep;
        public static double SoundingHalf => PipeHalf - SilentWide;
        public static double LaneWide => 2 * SoundingHalf / PipeLanes;
        public static double LaneX(int lane) => -SoundingHalf + LaneWide * (lane + .5);
        // A stage's foot, top and face.
        public static double StageFoot(int stage) => stage == 0 ? NorthPageY : PipeLedgeY;
        public static double StageTop(int stage) => stage == 0 ? PipeLedgeY : RoodY;
        public static double StageFace(int stage) => stage == 0 ? PipeWallZ : PipeWallZ2;

        // The speaking lane x lies in, or -1 (a silent lane, or off the face).
        public static int LaneAt(double x) => Math.Abs(x) >= SoundingHalf ? -1 : Math.Min(PipeLanes - 1, (int)Math.Floor((x + SoundingHalf) / LaneWide));

        // ------------------------------------------------------------------ the tribunes and ⑥ ⑦ the belfry bridges

        // The tribunes run along the side walls at RoodY, from TribuneIn to the hall's wall. The east one runs from bridge 1
        // north to the east walkway (EastTribuneZ1), which joins it to the rood loft; the west one from bridge 1 north to
        // WestTribuneZ1, its corner landing reaching in to WestCornerX1 from WestCornerZ0, where bridge 2 leaves. This is the
        // fold: back south along the east tribune and across the hall over the north page, more than FallRespawn + 1 over it,
        // looking down on the pack at the book and on the pipes. Nothing up here is within a leap of the rood loft but the
        // east walkway (the organ's case and the west tower stand between), so the fold is never cut short.
        public const double TribuneY = RoodY, TribuneIn = 13, EastTribuneZ1 = RoodZ1, WestTribuneZ1 = 128, WestCornerX1 = -6, WestCornerZ0 = 122;
        public static double TribuneZ0 => BridgeZ0[0] - BridgeHalf;

        // Two bridges with a bell and a glass screen each (spec ⑤: two bridges zigzagging up through the crossing tower).
        // Bridge 1 crosses the hall east to west, tribune to tribune; bridge 2 leaves the west tribune's corner for the altar's
        // foot, 3 m up. BridgeHalf either side (wide enough for bridge 2's three ropes).
        public const int BridgeCount = 2;
        public static readonly double[] BridgeX0 = { TribuneIn, -10 }, BridgeY0 = { TribuneY, TribuneY }, BridgeZ0 = { 101, 125 },
                                        BridgeX1 = { -TribuneIn, 0 }, BridgeY1 = { TribuneY, 15 }, BridgeZ1 = { 101, 156 };
        public const double BridgeHalf = 3.4;
        // On each bridge, s metres along it (flat): the ropes at RopeAlong, the glass screen at GlassAlong (spec: the rope 6 m
        // before the glass). Round the glass's ends a ledge LedgeWide outside the rail, LedgeHalfLong either side of the glass,
        // reached through a gap LedgeGap long in the rail at either end: a narrow way round with nothing on its far side.
        public const double RopeAlong = 12.5, GlassAlong = 18.5, LedgeWide = .9, LedgeHalfLong = 2, LedgeGap = 1.2;
        // The bells (BellD to the right of the bridge's middle line): two across bridge 1, both true - either rope rings it and
        // breaks the one glass; three across bridge 2, of which the round's seed makes one the true bell
        // (RoyalChapelRules.Devices: TrueRope) - bridge 2 is the catch-up. (12-22, the user: "다리 1 먼저 손봐": with one rope
        // twelve bots queued at bridge 1 for half a minute - one ring a 3 s cycle lets the ringer and a jumper or two
        // through; two ropes ring twice as often, and bridge 1 now shows the ropes that bridge 2 then makes a riddle of.)
        public const int BellCount = 5;
        public static readonly int[] BellBridge = { 0, 0, 1, 1, 1 }, BellRope = { 0, 1, 0, 1, 2 };
        public static readonly double[] BellD = { -1.7, 1.7, -2.2, 0, 2.2 };
        public static int RopeCount(int bridge) => bridge == 0 ? 2 : 3;

        // Whether every rope of the bridge rings its bell (bridge 1) or the seed picks one (bridge 2).
        public static bool AllTrue(int bridge) => bridge == 0;

        public static double BridgeRun(int bridge)
        {
            double dx = BridgeX1[bridge] - BridgeX0[bridge], dz = BridgeZ1[bridge] - BridgeZ0[bridge];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // Degrees: its heading (0 north, + east) and its rise.
        public static double BridgeYaw(int bridge) => Math.Atan2(BridgeX1[bridge] - BridgeX0[bridge], BridgeZ1[bridge] - BridgeZ0[bridge]) * Rad;
        public static double BridgeSlope(int bridge) => Math.Atan2(BridgeY1[bridge] - BridgeY0[bridge], BridgeRun(bridge)) * Rad;

        // The point s metres along a bridge's middle line, `d` to its right (east of its heading), on its floor.
        public static void BridgePoint(int bridge, double s, double d, out double x, out double y, out double z)
        {
            double run = BridgeRun(bridge), fx = (BridgeX1[bridge] - BridgeX0[bridge]) / run, fz = (BridgeZ1[bridge] - BridgeZ0[bridge]) / run;
            x = BridgeX0[bridge] + fx * s + fz * d;
            z = BridgeZ0[bridge] + fz * s - fx * d;
            y = BridgeY0[bridge] + (BridgeY1[bridge] - BridgeY0[bridge]) * s / run;
        }

        // A section point in a bridge's frame: s along, d to the right, h over its floor there.
        public static void BridgeFrame(int bridge, double x, double y, double z, out double s, out double d, out double h)
        {
            double run = BridgeRun(bridge), fx = (BridgeX1[bridge] - BridgeX0[bridge]) / run, fz = (BridgeZ1[bridge] - BridgeZ0[bridge]) / run;
            double px = x - BridgeX0[bridge], pz = z - BridgeZ0[bridge];
            s = px * fx + pz * fz;
            d = px * fz - pz * fx;
            h = y - (BridgeY0[bridge] + (BridgeY1[bridge] - BridgeY0[bridge]) * Math.Max(0, Math.Min(run, s)) / run);
        }

        // ------------------------------------------------------------------ ⑧ the altar

        // From the altar's foot (bridge 2's end .. StairsZ0) the altar steps (spec: 9 m, +3 m, 18.4 degrees, 10 m wide; here
        // 6 m and +2 m - the way has climbed enough by now) to the exit platform, the crown arch over it at ArchZ (spec
        // 8 x 6), the rose window over the gate.
        public const double StairsZ0 = 160, StairsZ1 = 166, AltarHalf = 5, PlatformHalf = 6, ArchZ = 171, ArchHalf = 4, ArchTall = 6;
        public static double StairsSlopeDegrees => Math.Atan2(ExitY - BridgeY1[1], StairsZ1 - StairsZ0) * Rad;

        // ------------------------------------------------------------------ checkpoints

        // CP0 the loft, CP1 the nave before the organ, CP2 the organ deck, CP3 the north page before the pipes, CP4 the rood
        // loft (facing east, the one way off it), CP5 the west tribune past bridge 1, CP6 the altar's foot. The floor each
        // one's trigger covers is CheckpointFloor*.
        public static readonly double[] CheckpointX = { 0, 0, 0, 0, 0, -15, 0 },
                                        CheckpointY = { Ground, NaveY, DeckY, NorthPageY, RoodY, TribuneY, 15 },
                                        CheckpointZ = { 3, 58, 76, 111, 117.6, 107, 158 },
                                        CheckpointYaw = { 0, 0, 0, 0, 90, 0, 0 },
                                        CheckpointWidth = { 12, 16, 16, 16, 4, 4, 10 },
                                        CheckpointFloorX0 = { -BalconyNarrowHalf, -ForecourtHalf, -DeckHalf, -BookHalf, -PipeHalf, -HallHalf, -AltarHalf },
                                        CheckpointFloorX1 = { BalconyNarrowHalf, ForecourtHalf, DeckHalf, BookHalf, PipeHalf, -TribuneIn, AltarHalf },
                                        CheckpointFloorZ0 = { 0, ForecourtZ0, OrganZ, 100, 115.6, 104.4, 156 },
                                        CheckpointFloorZ1 = { BalconyNarrowZ1, 62, 84, PlatformZ1, RoodZ1, 112, StairsZ0 };

        // ------------------------------------------------------------------ the route and the beats

        // The progress route, one way for both teams: through the middle drum, down the chute's middle, up the west pedal's
        // updraft onto the deck, over the west leaf, up the pipes' middle lane, east off the rood loft and back south along
        // the east tribune, west over bridge 1, north along the west tribune, up bridge 2 past its glass, up the altar steps.
        public static readonly double[] RouteX = { 0, 0, 0, 0, 0, 0, 0, -5.5, -5.5, -4.5, -3.4, -3.4, -3.4, 0, 0, 0, 0, 0, 15, 15, TribuneIn, -TribuneIn, -15, -15, -10, 0, 0, 0, 0 },
                                        RouteY = { Ground, Ground, Ground, Ground, NaveY, NaveY, NaveY, NaveY, DeckY + 2.4, DeckY, DeckY, DeckY, NorthPageY, NorthPageY, NorthPageY, PipeLedgeY,
                                                   RoodY, RoodY, RoodY, TribuneY, TribuneY, TribuneY, TribuneY, TribuneY, TribuneY, 15, 15, ExitY, ExitY },
                                        RouteZ = { 0, 12, 18, ChuteZ0, ChuteZ1, 58, 62, 65.75, 66, 73.5, 80, 89, 103, 111, 113.6, 114.8, 116.4, 117.6, 117.6, 101, 101, 101, 101, 124, 125,
                                                   156, StairsZ0, StairsZ1, ExitZ };
        // Each leg's beat (leg i runs from point i to point i + 1).
        public static readonly int[] RouteLeg = { 0, 1, 1, 2, 3, 3, 4, 4, 4, 5, 5, 6, 6, 6, 7, 7, 8, 8, 8, 9, 9, 9, 10, 10, 11, 12, 12, 12 };

        public const int BeatLoft = 0, BeatDrums = 1, BeatChute = 2, BeatNave = 3, BeatPedals = 4, BeatDeck = 5, BeatBook = 6, BeatPipes = 7, BeatEastTribune = 8,
                         BeatBridge1 = 9, BeatWestTribune = 10, BeatBridge2 = 11, BeatAltar = 12;
        public static readonly string[] BeatLabel = { "서쪽 발코니", "고해실 회전 드럼", "촛농 미끄럼길", "신랑", "오르간 풀무 페달", "오르간 다락", "성경책 투석기",
                                                      "오르간 파이프 벽", "동쪽 회랑", "종탑 다리 1", "서쪽 회랑", "종탑 다리 2 · 진짜 종", "장미창 제단" };
        // The beats' boxes, first match wins.
        public static readonly double[] BeatX0 = { -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -PipeHalf - 1, -PipeHalf - 1, -HallHalf, -HallHalf, -HallHalf, -HallHalf },
                                        BeatX1 = { HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, PipeHalf + 1, HallHalf, HallHalf, WestCornerX1, HallHalf, HallHalf },
                                        BeatY0 = { -3, -3, -10, -10, -10, -2, -2, 1, RoodY - .5, RoodY - 4, RoodY - 4, RoodY - 4, RoodY },
                                        BeatY1 = { 6, 6, 6, 6, 8, 8, 8, RoodY - .5, RoodY + 4, RoodY + 6, RoodY + 6, 21, 24 },
                                        BeatZ0 = { 0, 12.5, ChuteZ0, ChuteZ1, 62, OrganZ, 85, PipeWallZ - 1, 104.4, 94, 104.4, 121, 156 },
                                        BeatZ1 = { 12.5, ChuteZ0, ChuteZ1, 62, OrganZ, 85, PipeWallZ - 1, OrganCaseZ1, 121, 104.4, WestTribuneZ1 + 1, 156, ExitZ };

        // The beat a section point is in, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatLabel.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }
    }
}

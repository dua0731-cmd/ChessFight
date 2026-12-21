using System;

namespace ChessFight.Network
{
    // The Royal Chapel's layout (R1131): every floor, wall and device position, the checkpoints, the progress route and the
    // beats. What each device does over time is RoyalChapelRules.Devices.cs.
    //   The specification's coordinates are kept where they work (the screen at z 15, the organ at z 70, the belfry bridges'
    //   ends, the altar steps, the exit (0, 10, 204)); where they do not, ours, and why, is said where the number is.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the shell

        // The north wall with the exit gate in it (its sill is the exit platform).
        public const double ExitX = 0, ExitY = 10, ExitZ = 204, GateHalf = 4, GateTall = 6;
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
        // from GutterZ1 to BookZ1, and the exit platform on to PlatformZ1 (spec CP3 113). The spec's gutter was 3.5 m with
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

        // ------------------------------------------------------------------ ⑤ the belfry

        // Two bridges up through the crossing tower (spec: (0, 2.2, 116) -> (-6, 4.6, 148), then (-6, 4.6, 152) ->
        // (0, 7, 184)), BridgeHalf either side, with a landing between (CP4) and one at the far end (CP5).
        public const int BridgeCount = 2;
        public static readonly double[] BridgeX0 = { 0, -6 }, BridgeY0 = { NorthPageY, 4.6 }, BridgeZ0 = { PlatformZ1, 154 },
                                        BridgeX1 = { -6, 0 }, BridgeY1 = { 4.6, 7 }, BridgeZ1 = { 146, 184 };
        public const double BridgeHalf = 3;
        // The first landing (x LandingX0 .. LandingX1, z BridgeZ1[0] .. BridgeZ0[1]) and the second (AltarHalf either side,
        // BridgeZ1[1] .. StairsZ0).
        public const double LandingX0 = -11, LandingX1 = -1;
        // On each bridge, s metres along it (flat): the bell's rope at RopeAlong, the glass screen at GlassAlong (spec: the
        // rope 6 m before the glass). Round the glass's ends a ledge LedgeWide outside the rail, LedgeHalfLong either side of
        // the glass, reached through a gap LedgeGap long in the rail at either end: a narrow way round with nothing on its
        // far side.
        public const double RopeAlong = 12.5, GlassAlong = 18.5, LedgeWide = .9, LedgeHalfLong = 2, LedgeGap = 1.2;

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

        // ------------------------------------------------------------------ ⑥ the altar

        // From the second landing the altar steps (spec: z 188 .. 197, +3 m, 18.4 degrees, 10 m wide) to the exit platform,
        // the crown arch over it at ArchZ (spec 8 x 6), the rose window over the gate.
        public const double StairsZ0 = 188, StairsZ1 = 197, AltarHalf = 5, PlatformHalf = 6, ArchZ = 200, ArchHalf = 4, ArchTall = 6;
        public static double StairsSlopeDegrees => Math.Atan2(ExitY - BridgeY1[1], StairsZ1 - StairsZ0) * Rad;

        // ------------------------------------------------------------------ checkpoints

        // CP0 the loft, CP1 the nave before the organ, CP2 the organ deck, CP3 the north page's platform, CP4 the belfry's
        // landing, CP5 the altar's foot (the spec's six, where it put them, but CP1 a little on for the longer chute). The
        // floor each one's trigger covers is CheckpointFloor*.
        public static readonly double[] CheckpointX = { 0, 0, 0, 0, -6, 0 },
                                        CheckpointY = { Ground, NaveY, DeckY, NorthPageY, 4.6, 7 },
                                        CheckpointZ = { 3, 58, 76, 111, 150, 186 },
                                        CheckpointYaw = { 0, 0, 0, 0, 0, 0 },
                                        CheckpointWidth = { 12, 16, 16, 16, 10, 10 },
                                        CheckpointFloorX0 = { -BalconyNarrowHalf, -ForecourtHalf, -DeckHalf, -BookHalf, LandingX0, -AltarHalf },
                                        CheckpointFloorX1 = { BalconyNarrowHalf, ForecourtHalf, DeckHalf, BookHalf, LandingX1, AltarHalf },
                                        CheckpointFloorZ0 = { 0, ForecourtZ0, OrganZ, 100, 146, 184 },
                                        CheckpointFloorZ1 = { BalconyNarrowZ1, 62, 84, PlatformZ1, 154, StairsZ0 };

        // ------------------------------------------------------------------ the route and the beats

        // The progress route, one way for both teams: through the middle drum, down the chute's middle, up the west pedal's
        // updraft onto the deck, over the west leaf, up both bridges (past their glass), up the altar steps.
        public static readonly double[] RouteX = { 0, 0, 0, 0, 0, 0, 0, -5.5, -5.5, -4.5, -3.4, -3.4, -3.4, 0, 0, -6, -6, 0, 0, 0, 0 },
                                        RouteY = { Ground, Ground, Ground, Ground, NaveY, NaveY, NaveY, NaveY, DeckY + 2.4, DeckY, DeckY, DeckY, NorthPageY, NorthPageY, NorthPageY, 4.6, 4.6, 7, 7, ExitY, ExitY },
                                        RouteZ = { 0, 12, 18, ChuteZ0, ChuteZ1, 58, 62, 65.75, 66, 73.5, 80, 89, 103, 111, PlatformZ1, 146, 154, 184, StairsZ0, StairsZ1, ExitZ };
        // Each leg's beat (leg i runs from point i to point i + 1).
        public static readonly int[] RouteLeg = { 0, 1, 1, 2, 3, 3, 4, 4, 4, 5, 5, 6, 6, 6, 7, 8, 9, 10, 10, 10 };

        public const int BeatLoft = 0, BeatDrums = 1, BeatChute = 2, BeatNave = 3, BeatPedals = 4, BeatDeck = 5, BeatBook = 6,
                         BeatBridge1 = 7, BeatLanding = 8, BeatBridge2 = 9, BeatAltar = 10;
        public static readonly string[] BeatLabel = { "서쪽 발코니", "고해실 회전 드럼", "촛농 미끄럼길", "신랑", "오르간 풀무 페달", "오르간 다락", "성경책 투석기",
                                                      "종탑 다리 1", "종탑 쉼터", "종탑 다리 2", "장미창 제단" };
        // The beats' boxes, first match wins.
        public static readonly double[] BeatX0 = { -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf, -HallHalf },
                                        BeatX1 = { HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf, HallHalf },
                                        BeatY0 = { -3, -3, -10, -10, -10, -2, -2, -2, 2, 2, 4 },
                                        BeatY1 = { 6, 6, 6, 6, 8, 8, 8, 12, 12, 14, 18 },
                                        BeatZ0 = { 0, 12.5, ChuteZ0, ChuteZ1, 62, OrganZ, 85, PlatformZ1, 146, 154, 184 },
                                        BeatZ1 = { 12.5, ChuteZ0, ChuteZ1, 62, OrganZ, 85, PlatformZ1, 146, 154, 184, ExitZ };

        // The beat a section point is in, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatLabel.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }
    }
}

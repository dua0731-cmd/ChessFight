using System;

namespace ChessFight.Network
{
    // The Royal Chapel's layout (R1131 v3, 12-23, structure 가 "신랑을 X자로"): every room, floor, wall and device position but
    // the font's and the light's (their own files), the checkpoints, the progress route and the beats. What each device does
    // over time is RoyalChapelRules.Devices.cs.
    //   The nave is crossed twice, as an X: down on the wax chute from the loft in the south-east to the organ in the north-
    //   west, and back over it from the west gallery in the south-west to the east gallery in the north-east on the light.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the levels

        // The entry at Ground; the north balcony, the loft and the porch at LoftY; the nave's floor at NaveY; both galleries,
        // the bridge of light and the bell bridge's start at GalleryY; the altar's foot, the gate; the belfry's floor far below
        // the bell bridge, where nobody comes down alive (its kill volume reaches up to KillTop).
        public const double LoftY = 5, NaveY = -3, GalleryY = 7.4, AltarY = 10.4, ExitY = 12.4, DeepY = -8, KillTop = -6.5;

        // ------------------------------------------------------------------ ② the loft and the confessional screen

        // Behind the baptistery's north wall the loft, LoftHalf either side; the screen across it at ScreenZ, ScreenTall over
        // the loft, never climbed. In it three confessional drums: each DrumRadius, turning about its upright axis.
        public const double LoftHalf = 9, ScreenZ = 40, ScreenThick = .3, ScreenTall = 8;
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

        // ------------------------------------------------------------------ ③ the wax chute

        // From the porch behind the screen down across the nave to the north-west: ChuteFrame's origin is the middle of its
        // mouth, `on` down its middle line. ChuteRun long on the plan, 8 m down (18.8 degrees, still a pawn's floor),
        // ChuteHalf either side between walls ChuteSide tall. The wax runs (WaxFlow down the slope, ChapelWaxFlow): a pawn on
        // it slides down at its own pace plus the wax's, steers round the drips, and cannot walk back up.
        public const double ChuteX = 0, ChuteZ = 49, ChuteYaw = -45, ChuteRun = 23.5, ChuteHalf = 5, ChuteSide = 1.4, WaxFlow = 3.0;
        public static readonly Turned ChuteFrame = new Turned(ChuteX, ChuteZ, ChuteYaw);
        // The porch reaches the mouth: its straight part ends level with the mouth's west corner, the rest with the mouth.
        public static double PorchZ1 => ChuteZ - ChuteHalf * Sin(45);
        public static double ChuteSlopeDegrees => Math.Atan2(LoftY - NaveY, ChuteRun) * Rad;

        // The floor's height `on` metres down the chute (the porch before it, the nave's floor after it).
        public static double ChuteY(double on) => on <= 0 ? LoftY : on >= ChuteRun ? NaveY : LoftY + (NaveY - LoftY) * on / ChuteRun;

        // ------------------------------------------------------------------ the nave

        // NaveX0 .. NaveX1 across, NaveZ0 .. NaveZ1 along; its east wall carries the rose window, its west wall the organ. At
        // its south-east corner it opens to the porch, whose floor stands LoftY over it.
        public const double NaveX0 = -29, NaveX1 = 5, NaveZ0 = 45.4, NaveZ1 = 92;

        // ------------------------------------------------------------------ ④ the organ's pipes on the west wall

        // The organ stands against the west wall, climbed in two stages: from the nave's floor (NaveY) to its ledge at
        // PipeLedgeY, PipeLedgeDeep deep, then from the ledge to the west gallery (GalleryY) - each a climb a rook makes in one
        // breath. OrganFrame faces it: `on` into the face (its stage 1 face at 0), `right` north along it. The face is PipeHalf
        // either side: its middle PipeLanes lanes, LaneWide each, are the organ's speaking pipes (the tune: .Devices.cs), the
        // SilentWide lane at either end plain stone - safe, one climber wide. A tower ends the ledge at both ends, TowerWide
        // wide, TowerOut before the face and up to TowerTop, so nobody goes round the ends - or leaps from the top's south end
        // to the bridge of light's side.
        public const double OrganX = -23.4, OrganZ = 71.7, PipeLedgeY = 2.2, PipeLedgeDeep = 1.8, PipeHalf = 6.7, SilentWide = 1.5, TowerWide = 1.5, TowerOut = .4, TowerTop = 12;
        public const int PipeLanes = 4, PipeStages = 2;
        public static readonly Turned OrganFrame = new Turned(OrganX, OrganZ, -90);
        public static double SoundingHalf => PipeHalf - SilentWide;
        public static double LaneWide => 2 * SoundingHalf / PipeLanes;
        public static double LaneX(int lane) => -SoundingHalf + LaneWide * (lane + .5);
        // A stage's foot, top and face (OrganFrame's `on`).
        public static double StageFoot(int stage) => stage == 0 ? NaveY : PipeLedgeY;
        public static double StageTop(int stage) => stage == 0 ? PipeLedgeY : GalleryY;
        public static double StageFace(int stage) => stage == 0 ? 0 : PipeLedgeDeep;

        // The speaking lane x along the face lies in, or -1 (a silent lane, or off the face).
        public static int LaneAt(double x) => Math.Abs(x) >= SoundingHalf ? -1 : Math.Min(PipeLanes - 1, (int)Math.Floor((x + SoundingHalf) / LaneWide));

        // ------------------------------------------------------------------ the galleries

        // The west gallery runs along the west wall from the organ's top south to the nave's south wall, out to GalleryX1: its
        // open edge there, from the south corner's slanting end to where the lattice's side leaves it (WestOpenZ1), is where
        // one reads the window and steps onto the light. North of that a rail, up to the organ's south tower.
        public const double GalleryX1 = -25;
        public static double WestOpenZ1 => LightZ0 + LightHalf * Math.Sqrt(2);
        // The corner before the lattice's start line, east of the gallery's edge: its far point.
        public static void WestCorner(out double x, out double z) => LightFrame.To(LightHalf, 0, out x, out z);

        // The east gallery, between the lattice's end line, the east wall and the bell bridge's start: its four corners, round
        // the way the clock goes from the lattice's left corner.
        public static void EastGallery(double[] x, double[] z)
        {
            LightFrame.To(-LightHalf, LightLong, out x[0], out z[0]);
            BridgeFrame.To(-BridgeHalf, 0, out x[1], out z[1]);
            BridgeFrame.To((NaveX1 - BridgeX0) / BridgeFrame.Fz, 0, out x[2], out z[2]);
            LightFrame.To((NaveX1 - LightX0 - LightFrame.Fx * LightLong) / LightFrame.Fz, LightLong, out x[3], out z[3]);
        }

        // ------------------------------------------------------------------ ⑥ the bell bridge

        // From the east gallery north-west through the nave's north wall into the belfry and up 3 m to the altar's foot:
        // BridgeHalf either side between rails, nothing under it. GateCount glass screens shut it (GateGlass metres along),
        // RopesPerGate ropes before each (GateRope; RopeD to the right of its middle line), one of them the true bell's
        // (.Devices.cs). BridgeFrame: s along it, d to its right.
        public const double BridgeX0 = .5, BridgeZ0 = 87, BridgeX1 = -12, BridgeZ1 = 117, BridgeHalf = 3.4;
        public const int GateCount = 2, RopesPerGate = 3, BellCount = GateCount * RopesPerGate;
        public static readonly double[] GateRope = { 4.5, 16 }, GateGlass = { 10.5, 22 }, RopeD = { -2.2, 0, 2.2 };
        public static readonly Turned BridgeFrame = new Turned(BridgeX0, BridgeZ0, Math.Atan2(BridgeX1 - BridgeX0, BridgeZ1 - BridgeZ0) * Rad);
        public static double BridgeRun => Math.Sqrt((BridgeX1 - BridgeX0) * (BridgeX1 - BridgeX0) + (BridgeZ1 - BridgeZ0) * (BridgeZ1 - BridgeZ0));
        public static double BridgeYaw => BridgeFrame.Yaw;
        public static double BridgeSlope => Math.Atan2(AltarY - GalleryY, BridgeRun) * Rad;
        public static double BridgeY(double s) => GalleryY + (AltarY - GalleryY) * Math.Max(0, Math.Min(BridgeRun, s)) / BridgeRun;
        public static int BellGate(int bell) => bell / RopesPerGate;
        public static int BellRope(int bell) => bell % RopesPerGate;

        // The point s metres along the bridge's middle line, d to its right, on its floor.
        public static void BridgePoint(double s, double d, out double x, out double y, out double z)
        {
            BridgeFrame.To(d, s, out x, out z);
            y = BridgeY(s);
        }

        // A section point in the bridge's frame: s along, d to the right, h over its floor there.
        public static void OnBridge(double x, double y, double z, out double s, out double d, out double h)
        {
            BridgeFrame.From(x, z, out d, out s);
            h = y - BridgeY(s);
        }

        // The belfry round it: from the nave's north wall to the altar's room.
        public const double BelfryX0 = -22, BelfryX1 = NaveX1, BelfryZ1 = 115, ArchX0 = -7.4, ArchX1 = 4.4, ArchTop = 24;

        // ------------------------------------------------------------------ ⑦ the altar

        // From the altar's foot (the bridge's end .. StairsZ0) the altar steps to the exit platform, the crown canopy over it at
        // ArchZ, the gate in the north wall.
        public const double AltarX = BridgeX1, AltarZ0 = BridgeZ1, StairsZ0 = 121, StairsZ1 = 127, AltarHalf = 5, PlatformHalf = 6, AltarRoomHalf = 7,
                            ArchZ = 132, ArchHalf = 4, ArchTall = 6;
        public const double ExitX = AltarX, ExitZ = 136, GateHalf = 4, GateTall = 6;
        public static double StairsSlopeDegrees => Math.Atan2(ExitY - AltarY, StairsZ1 - StairsZ0) * Rad;

        // ------------------------------------------------------------------ checkpoints

        // CP0 the entry balcony, CP1 the north balcony, CP2 the nave before the organ, CP3 the west gallery (facing the light),
        // CP4 the island half way over the bridge of light, CP5 the east gallery, CP6 the altar's foot. Each one's trigger
        // covers the floor given in its own frame (right0 .. right1 across its way, on0 .. on1 along it); the island's reaches
        // across the whole bridge, so whoever runs past beside it has come half way too.
        public static readonly double[] CheckpointX = { 0, -.8, -21.2, -27, LightX0 + 18 * Diagonal, 1.2, AltarX },
                                        CheckpointY = { Ground, LoftY, NaveY, GalleryY, GalleryY - PaneUnder, GalleryY, AltarY },
                                        CheckpointZ = { 3, 33.4, OrganZ, 57, LightZ0 + 18 * Diagonal, 82.6, 119 },
                                        CheckpointYaw = { 0, 0, -90, 90, LightYaw, -22.62, 0 },
                                        CheckpointWidth = { 12, 7, 9, 9, 4, 6, 10 };
        public static readonly double[] CheckpointRight0 = { -6, -5.7, -9, -6.5, -LightHalf, -5.2, -5 }, CheckpointRight1 = { 6, 3.7, 9, 11.6, LightHalf, 6, 5 },
                                        CheckpointOn0 = { -3, -3.4, -4, -2, -2, -.5, -2 }, CheckpointOn1 = { 3, 3.6, 2.2, 2, 2, 3.4, 2 };
        const double Diagonal = .70710678118654752;   // a metre along a 45 degree way, on either axis
        // CP4's spots stand on the light's island, not on a floor of the building.
        public const int IslandCheckpoint = 4;

        // ------------------------------------------------------------------ the route and the beats

        // The progress route, one way for both teams: round the font on the outer dishes to the east landing, up the stair,
        // through the middle drum, down the chute's middle, up the organ's middle, along the west gallery, up the bridge of
        // light on its right side (the panes of that side make an unbroken row), the east gallery, the bell bridge, the altar.
        public static readonly double[] RouteX, RouteY, RouteZ;
        // Each leg's beat (leg i runs from point i to point i + 1).
        public static readonly int[] RouteLeg;

        public const int BeatFont = 0, BeatStair = 1, BeatDrums = 2, BeatChute = 3, BeatPipes = 4, BeatWest = 5, BeatLight = 6, BeatEast = 7, BeatBells = 8, BeatAltar = 9;
        public static readonly string[] BeatLabel = { "세례반 소용돌이", "세례당 층계", "고해실 회전 드럼", "촛농 미끄럼길", "오르간 파이프 벽", "서쪽 회랑", "장미창 빛다리",
                                                      "동쪽 회랑", "종탑 · 진짜 종", "왕관 제단" };

        static RoyalChapelRules()
        {
            var x = new System.Collections.Generic.List<double>();
            var y = new System.Collections.Generic.List<double>();
            var z = new System.Collections.Generic.List<double>();
            var legs = new System.Collections.Generic.List<int>();
            void To(int beat, double px, double py, double pz)
            {
                if (x.Count > 0) legs.Add(beat);
                x.Add(px);
                y.Add(py);
                z.Add(pz);
            }
            void Ring(int beat, double a, double r, double py)
            {
                FontPoint(a, r, out double px, out double pz);
                To(beat, px, py, pz);
            }
            void On(int beat, Turned frame, double right, double on, double py)
            {
                frame.To(right, on, out double px, out double pz);
                To(beat, px, py, pz);
            }
            To(BeatFont, 0, Ground, 0);
            To(BeatFont, 0, Ground, BalconyZ1 - .4);
            for (int a = 180; a <= 450; a += 30) Ring(BeatFont, a, OuterR, DishTop);
            Ring(BeatFont, 93, StairIn, LandingY);
            for (int i = 0; i <= 4; i++)
            {
                double a = StairA0 + (StairA1 - StairA0) * i / 4;
                Ring(BeatStair, a, StairMid, StairY(a));
            }
            To(BeatDrums, 0, LoftY, 32.6);
            To(BeatDrums, 0, LoftY, 36.4);
            To(BeatDrums, 0, LoftY, PorchZ1);
            To(BeatChute, ChuteX, LoftY, ChuteZ);
            On(BeatChute, ChuteFrame, 0, ChuteRun, NaveY);
            On(BeatPipes, OrganFrame, 0, -.6, NaveY);
            On(BeatPipes, OrganFrame, 0, .1, PipeLedgeY);
            On(BeatPipes, OrganFrame, 0, PipeLedgeDeep - .1, PipeLedgeY);
            On(BeatPipes, OrganFrame, 0, PipeLedgeDeep + .1, GalleryY);
            To(BeatWest, -27, GalleryY, OrganZ - 1.6);
            To(BeatWest, -27, GalleryY, 53);
            On(BeatLight, LightFrame, 3, 0, GalleryY);
            On(BeatLight, LightFrame, 3, 31, GalleryY);
            On(BeatLight, LightFrame, 1, 34, GalleryY);
            On(BeatLight, LightFrame, 0, LightLong, GalleryY);
            To(BeatEast, 1.2, GalleryY, 82.6);
            To(BeatEast, BridgeX0, GalleryY, BridgeZ0);
            To(BeatBells, BridgeX1, AltarY, BridgeZ1);
            To(BeatAltar, AltarX, AltarY, StairsZ0);
            To(BeatAltar, AltarX, ExitY, StairsZ1);
            To(BeatAltar, ExitX, ExitY, ExitZ);
            RouteX = x.ToArray();
            RouteY = y.ToArray();
            RouteZ = z.ToArray();
            RouteLeg = legs.ToArray();
        }

        // The beats' boxes (a beat may have more than one), first match wins.
        public static readonly int[] BoxBeat = { BeatStair, BeatStair, BeatDrums, BeatFont, BeatWest, BeatPipes, BeatEast, BeatLight, BeatChute, BeatPipes, BeatAltar, BeatBells };
        public static readonly double[] BoxX0 = { 11.3, 2.2, -LoftHalf, -17.5, NaveX0, NaveX0, -2.6, GalleryX1, -20.4, NaveX0, -19, BelfryX0 },
                                        BoxX1 = { 17.5, 17.5, LoftHalf, 17.5, GalleryX1, -20.4, NaveX1, NaveX1, LoftHalf, NaveX1, -5, BelfryX1 },
                                        BoxY0 = { LandingY - .1, 1.2, LoftY - .5, -3, GalleryY - .3, NaveY - 1, GalleryY - .5, GalleryY - 1.6, NaveY - 1, NaveY - 1, AltarY - 1, GalleryY - 9 },
                                        BoxY1 = { 10, 10, LoftY + 5, 12, GalleryY + 6, GalleryY - .1, GalleryY + 6, GalleryY + 6, LoftY + 3, GalleryY - 2, ExitY + 8, AltarY + 12 },
                                        BoxZ0 = { 12, 25, 29.8, 0, NaveZ0, 62, 80, NaveZ0, 42, NaveZ0, AltarZ0, 80 },
                                        BoxZ1 = { FontZ + RoomIn, FontZ + RoomIn, 45.5, FontZ + RoomIn, 81, 80.5, 88.9, 86, 68, NaveZ1, ExitZ, AltarZ0 + 2 };

        // The beat a section point is in, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BoxBeat.Length; i++)
                if (x >= BoxX0[i] && x <= BoxX1[i] && y >= BoxY0[i] && y <= BoxY1[i] && z >= BoxZ0[i] && z <= BoxZ1[i]) return BoxBeat[i];
            return -1;
        }
    }
}

using System;

namespace ChessFight.Network
{
    // The Royal Chapel's layout (R1131 v3, 12-23, structure 가 "신랑을 X자로"; v4 the same day: the organ and the last course
    // made anew; v5, 12-24: what stands on the chute, the organ's first act and the censers; v6, 12-24: the waves of wax on the stair):
    // every room, floor, wall and device position but the font's, the stair's, the votive candles', the light's, the organ's and the
    // censers' (their own files), the checkpoints, the progress route and the beats. What the drums do over time is .Devices.cs.
    //   The nave is crossed twice, as an X: down on the wax chute from the loft in the south-east to the organ in the north-
    //   west, and back over it from the west gallery in the south-west to the east gallery in the north-east on the light.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the levels

        // The entry at Ground; the north balcony, the loft and the porch at LoftY; the nave's floor at NaveY; both galleries,
        // the bridge of light and the censers' start at GalleryY; the altar's foot, the gate (v4: 1.6 m lower than they were);
        // the crossing's floor far below the censers, where nobody comes down alive (its kill volume reaches up to KillTop).
        public const double LoftY = 5, NaveY = -3, GalleryY = 7.4, AltarY = 8.8, ExitY = 10.8, DeepY = -8, KillTop = -6.5;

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
        // it slides down at its own pace plus the wax's, steers between the votive candles, and cannot walk back up.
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
        // The court before the organ, where the chute sets one down: out to CourtX1, its low east wall slanting there from the chute's
        // foot to CourtZ (v5: wide enough to walk along the keyboards and look up at all three).
        public const double CourtX1 = -7, CourtZ = 75.5;

        // ------------------------------------------------------------------ the galleries

        // The west gallery runs along the west wall from its north end (GalleryZ1), where one lands from the last trumpet, south
        // to the nave's south wall, out to GalleryX1: its open edge there, from the south corner's slanting end to where the
        // lattice's side leaves it (WestOpenZ1), is where one reads the window and steps onto the light. North of that a rail.
        public const double GalleryX1 = -25, GalleryZ1 = 65;
        public static double WestOpenZ1 => LightZ0 + LightHalf * Math.Sqrt(2);
        // The corner before the lattice's start line, east of the gallery's edge: its far point.
        public static void WestCorner(out double x, out double z) => LightFrame.To(LightHalf, 0, out x, out z);

        // The east gallery, between the lattice's end line, the east wall and the edge the censers come to: its four corners, round
        // the way the clock goes from the lattice's left corner.
        public static void EastGallery(double[] x, double[] z)
        {
            LightFrame.To(-LightHalf, LightLong, out x[0], out z[0]);
            BridgeFrame.To(-BridgeHalf, 0, out x[1], out z[1]);
            BridgeFrame.To((NaveX1 - BridgeX0) / BridgeFrame.Fz, 0, out x[2], out z[2]);
            LightFrame.To((NaveX1 - LightX0 - LightFrame.Fx * LightLong) / LightFrame.Fz, LightLong, out x[3], out z[3]);
        }

        // ------------------------------------------------------------------ the crossing

        // The crossing the censers hang over, between the nave's north wall (its arch ArchX0 .. ArchX1, from ArchSill up to ArchTop,
        // takes the first of them, foot and all) and the altar's room.
        public const double BelfryX0 = -22, BelfryX1 = NaveX1, BelfryZ1 = 115, ArchX0 = -9.4, ArchX1 = 4.4, ArchSill = 3.2, ArchTop = 26;

        // ------------------------------------------------------------------ ⑦ the altar

        // From the altar's foot (AltarZ0 .. StairsZ0; before it an apron out to where the way over ends, square to it) the altar
        // steps to the exit platform, the crown canopy over it at ArchZ, the gate in the north wall.
        public const double AltarX = BridgeX1, AltarZ0 = 118.4, StairsZ0 = 121, StairsZ1 = 127, AltarHalf = 5, PlatformHalf = 6, AltarRoomHalf = 7,
                            ArchZ = 132, ArchHalf = 4, ArchTall = 6;
        public const double ExitX = AltarX, ExitZ = 136, GateHalf = 4, GateTall = 6;
        public static double StairsSlopeDegrees => Math.Atan2(ExitY - AltarY, StairsZ1 - StairsZ0) * Rad;

        // ------------------------------------------------------------------ checkpoints

        // CP0 the entry balcony, CP1 the east landing at the stair's foot (v6; whom the angel's jet throws up never comes by it: only a
        // higher number counts), CP2 the north balcony, CP3 the porch at the chute's mouth (v5: whoever drops into an empty socket
        // begins there again), CP4 the nave before the organ, CP5 the organ's walk (facing down the trumpets), CP6 the west gallery
        // (facing the light), CP7 the island half way over the bridge of light, CP8 the east gallery, CP9 the altar's foot. Each one's
        // trigger covers the floor given in its own frame (right0 .. right1 across its way, on0 .. on1 along it); the island's reaches
        // across the whole bridge, so whoever runs past beside it has come half way too.
        public static readonly double[] CheckpointX = { 0, FontX + LandingMid * Sin(90 + LandingYaw), -.8, ChuteX + PorchBefore * Diagonal, -14.2, -25.2, -27, LightX0 + 18 * Diagonal, 1.2, AltarX },
                                        CheckpointY = { Ground, LandingY, LoftY, LoftY, NaveY, LedgeY, GalleryY, GalleryY - PaneUnder, GalleryY, AltarY },
                                        CheckpointZ = { 3, FontZ + LandingMid * Cos(90 + LandingYaw), 33.4, ChuteZ - PorchBefore * Diagonal, 74, LedgeWalkMid, 57, LightZ0 + 18 * Diagonal, 82.6, 119.8 },
                                        CheckpointYaw = { 0, LandingYaw, 0, ChuteYaw, -20, 180, 90, LightYaw, -22.62, 0 },
                                        CheckpointWidth = { 12, 4.6, 7, 8, 6, 6, 9, 4, 6, 10 };
        public static readonly double[] CheckpointRight0 = { -6, -2.8, -5.7, -ChuteHalf, -7, -5, -6.5, -LightHalf, -5.2, -5 }, CheckpointRight1 = { 6, 2.5, 3.7, ChuteHalf, 7, 4, 11.6, LightHalf, 6, 5 },
                                        CheckpointOn0 = { -3, -2.9, -3.4, -1.8, -4, -.7, -2, -2, -.5, -1.4 }, CheckpointOn1 = { 3, 2.4, 3.6, 1.9, 4, .75, 2, 2, 3.4, 1.2 };
        const double PorchBefore = 2.2;                                     // CP3, before the chute's mouth
        const double LedgeWalkMid = OrganZ - OrganHalf - LedgeWalk / 2;      // the middle of the organ's walk
        const double Diagonal = .70710678118654752;   // a metre along a 45 degree way, on either axis
        // CP7's spots stand on the light's island, not on a floor of the building.
        public const int IslandCheckpoint = 7;

        // ------------------------------------------------------------------ the route and the beats

        // The progress route, one way for both teams: round the font on the outer dishes to the east landing, up the stair past the
        // open side of each shell, through the middle drum, down the chute's middle, up the organ's keyboards, over its trumpets, along the west gallery, up
        // the bridge of light on its right side (the panes of that side make an unbroken row), the east gallery, over the
        // crossing, the altar.
        public static readonly double[] RouteX, RouteY, RouteZ;
        // Each leg's beat (leg i runs from point i to point i + 1).
        public static readonly int[] RouteLeg;

        public const int BeatFont = 0, BeatStair = 1, BeatDrums = 2, BeatChute = 3, BeatKeys = 4, BeatTrumpets = 5, BeatWest = 6, BeatLight = 7, BeatEast = 8,
                         BeatCensers = 9, BeatAltar = 10;
        public static readonly string[] BeatLabel = { "세례반 소용돌이", "촛농 물결 층계", "고해실 회전 드럼", "봉헌초 핀볼", "오르간 1막 · 건반 세 단", "오르간 2막 · 나팔관",
                                                      "서쪽 회랑", "장미창 빛다리", "동쪽 회랑", "향로 요람", "왕관 제단" };

        public const double TrumpetMid = (TrumpetX0 + TrumpetX1) / 2 - .4;   // where one runs along the trumpets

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
            for (int k = -1; k <= ScallopCount; k++)
            {
                double s = ScallopGap * (k + 1), a = StairAngle(s);
                Ring(BeatStair, a, LaneR(s), StairY(a));
            }
            To(BeatDrums, 0, LoftY, 32.6);
            To(BeatDrums, 0, LoftY, 36.4);
            To(BeatDrums, 0, LoftY, PorchZ1);
            To(BeatChute, ChuteX, LoftY, ChuteZ);
            On(BeatChute, ChuteFrame, 0, ChuteRun, NaveY);
            // Up a keyboard at a time on a key in its middle, to the ledge and its walk.
            On(BeatKeys, OrganFrame, KeyX(4), -.8, NaveY);
            for (int k = 0; k < KeyboardCount; k++)
            {
                On(BeatKeys, OrganFrame, KeyX(4), k * KeyDeep + .5, KeyLowY(k));
                On(BeatKeys, OrganFrame, KeyX(4), (k + 1) * KeyDeep - .5, KeyRestY(k));
            }
            To(BeatKeys, TrumpetMid, LedgeY, OrganZ - OrganHalf);
            To(BeatKeys, TrumpetMid, LedgeY, LedgeSouth);
            for (int k = 0; k < TrumpetCount; k++) To(BeatTrumpets, TrumpetMid, TrumpetTop(k), TrumpetZ(k));
            To(BeatTrumpets, -27, GalleryY, GalleryZ1);
            To(BeatWest, -27, GalleryY, 53);
            On(BeatLight, LightFrame, 3, 0, GalleryY);
            On(BeatLight, LightFrame, 3, 31, GalleryY);
            On(BeatLight, LightFrame, 1, 34, GalleryY);
            On(BeatLight, LightFrame, 0, LightLong, GalleryY);
            To(BeatEast, 1.2, GalleryY, 82.6);
            To(BeatEast, BridgeX0, GalleryY, BridgeZ0);
            To(BeatCensers, BridgeX1, AltarY, BridgeZ1);
            To(BeatAltar, AltarX, AltarY, StairsZ0);
            To(BeatAltar, AltarX, ExitY, StairsZ1);
            To(BeatAltar, ExitX, ExitY, ExitZ);
            RouteX = x.ToArray();
            RouteY = y.ToArray();
            RouteZ = z.ToArray();
            RouteLeg = legs.ToArray();
        }

        // The beats' boxes (a beat may have more than one), first match wins.
        public static readonly int[] BoxBeat = { BeatStair, BeatStair, BeatDrums, BeatFont, BeatWest, BeatKeys, BeatTrumpets, BeatEast, BeatLight, BeatChute, BeatKeys, BeatAltar, BeatCensers };
        public static readonly double[] BoxX0 = { 11.3, 2.2, -LoftHalf, -17.5, NaveX0, NaveX0, NaveX0, -2.6, GalleryX1, -20.4, NaveX0, -19, BelfryX0 },
                                        BoxX1 = { 17.5, 17.5, LoftHalf, 17.5, GalleryX1, OrganX + .3, PitX1, NaveX1, NaveX1, LoftHalf, NaveX1, -5, BelfryX1 },
                                        BoxY0 = { LandingY - .1, 1.2, LoftY - .5, -3, GalleryY - .3, NaveY - 1, NaveY, GalleryY - .5, GalleryY - 1.6, NaveY - 1, NaveY - 1, AltarY - 1, GalleryY - 9 },
                                        BoxY1 = { 10, 10, LoftY + 5, 12, GalleryY + 6, LedgeY + 4, GalleryY + 4, GalleryY + 6, GalleryY + 6, LoftY + 3, GalleryY - 2, ExitY + 8, AltarY + 12 },
                                        BoxZ0 = { 12, 25, 29.8, 0, NaveZ0, OrganZ - OrganHalf - LedgeWalk, GalleryZ1, 80, NaveZ0, 42, NaveZ0, BridgeZ1 - 1.4, 80 },
                                        BoxZ1 = { FontZ + RoomIn, FontZ + RoomIn, 45.5, FontZ + RoomIn, GalleryZ1, NaveZ1, OrganZ - OrganHalf - LedgeWalk, 88.9, 86, 68, NaveZ1, ExitZ, AltarZ0 + 2 };

        // The beat a section point is in, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BoxBeat.Length; i++)
                if (x >= BoxX0[i] && x <= BoxX1[i] && y >= BoxY0[i] && y <= BoxY1[i] && z >= BoxZ0[i] && z <= BoxZ1[i]) return BoxBeat[i];
            return -1;
        }
    }
}

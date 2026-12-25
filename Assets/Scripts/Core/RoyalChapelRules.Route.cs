using System;

namespace ChessFight.Network
{
    // The Royal Chapel's layout (R1186 v3, 12-23, structure 가 "신랑을 X자로"; v4 the same day: the organ and the last course
    // made anew; v5, 12-24: what stands on the chute, the organ's first act and the censers; v6, 12-24: the waves on the stair; v8, 12-25:
    // the court is wider, and the three drums stand in the chapel's front as its doors: from them on everything lies 5.7 m further north):
    // every room, floor, wall and device position but the font's, the stairs', the votive candles', the light's, the organ's and the
    // censers' (their own files), the checkpoints, the progress route and the beats. What the doors do over time is .Devices.cs.
    //   The nave is crossed twice, as an X: down on the wax chute from the loft in the south-east to the organ in the north-
    //   west, and back over it from the west gallery in the south-west to the east gallery in the north-east on the light.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the levels

        // The entry at Ground; the terrace before the doors and the porch behind them at LoftY; the nave's floor at NaveY; both galleries,
        // the bridge of light and the censers' start at GalleryY; the altar's foot, the gate (v4: 1.6 m lower than they were);
        // the crossing's floor far below the censers, where nobody comes down alive (its kill volume reaches up to KillTop).
        public const double LoftY = 5, NaveY = -3, GalleryY = 7.4, AltarY = 8.8, ExitY = 10.8, DeepY = -8, KillTop = -6.5;

        // ------------------------------------------------------------------ ② the chapel's doors

        // In the court's north wall, the chapel's front, three revolving doors: drums, each DrumRadius, turning about an upright axis at
        // ScreenZ, so that they come just up to the front's face; before each the front is open DoorHalf either side of its middle,
        // DoorTall over the terrace. At ScreenZ a screen between them, ScreenTall over the floor, never climbed; behind it the porch,
        // LoftHalf either side.
        public const double LoftHalf = 9, ScreenZ = FacadeZ + DrumRadius, ScreenThick = .3, ScreenTall = 8, DoorHalf = 1.85, DoorTall = 3.45;
        public const int DrumCount = 3;
        public static readonly double[] DrumX = { -5.8, 0, 5.8 };
        // The drum: a floor disc DrumFloorTop over the terrace (a step), a grid wall across its middle
        // (it parts the south compartment from the north one), and a shell DrumShellThick thick standing DrumTall
        // with an opening DrumOpenHalf either side of its south and north. Outside the shell a static housing (HousingIn ..
        // HousingOut) covers its east and west, 90 +- HousingHalf degrees, so a shell turned a quarter is still a closed drum.
        public const double DrumRadius = 2.4, DrumTall = 3.2, DrumFloorTop = .1, DrumShellThick = .15, DrumGridThick = .15,
                            DrumOpenHalf = 38, HousingIn = 2.55, HousingOut = 2.75, HousingHalf = 47;

        // ------------------------------------------------------------------ ③ the wax chute

        // From the porch behind the screen down across the nave to the north-west: ChuteFrame's origin is the middle of its
        // mouth, `on` down its middle line. ChuteRun long on the plan, 8 m down (18.8 degrees, still a pawn's floor),
        // ChuteHalf either side between walls ChuteSide tall. The wax runs (WaxFlow down the slope, ChapelWaxFlow): a pawn on
        // it slides down at its own pace plus the wax's, steers between the votive candles, and cannot walk back up.
        public const double ChuteX = 0, ChuteZ = 54.7, ChuteYaw = -45, ChuteRun = 23.5, ChuteHalf = 5, ChuteSide = 1.4, WaxFlow = 3.0;
        public static readonly Turned ChuteFrame = new Turned(ChuteX, ChuteZ, ChuteYaw);
        // The porch reaches the mouth: its straight part ends level with the mouth's west corner, the rest with the mouth.
        public static double PorchZ1 => ChuteZ - ChuteHalf * Sin(45);
        public static double ChuteSlopeDegrees => Math.Atan2(LoftY - NaveY, ChuteRun) * Rad;

        // The floor's height `on` metres down the chute (the porch before it, the nave's floor after it).
        public static double ChuteY(double on) => on <= 0 ? LoftY : on >= ChuteRun ? NaveY : LoftY + (NaveY - LoftY) * on / ChuteRun;

        // ------------------------------------------------------------------ the nave

        // NaveX0 .. NaveX1 across, NaveZ0 .. NaveZ1 along; its east wall carries the rose window, its west wall the organ. At
        // its south-east corner it opens to the porch, whose floor stands LoftY over it.
        public const double NaveX0 = -29, NaveX1 = 5, NaveZ0 = 51.1, NaveZ1 = 97.7;
        // The court before the organ, where the chute sets one down: out to CourtX1, its low east wall slanting there from the chute's
        // foot to CourtZ (v5: wide enough to walk along the keyboards and look up at all three).
        public const double CourtX1 = -7, CourtZ = 81.2;

        // ------------------------------------------------------------------ the galleries

        // The west gallery runs along the west wall from its north end (GalleryZ1), where one lands from the last trumpet, south
        // to the nave's south wall, out to GalleryX1: its open edge there, from the south corner's slanting end to where the
        // lattice's side leaves it (WestOpenZ1), is where one reads the window and steps onto the light. North of that a rail.
        public const double GalleryX1 = -25, GalleryZ1 = 70.7;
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
        public const double BelfryX0 = -22, BelfryX1 = NaveX1, BelfryZ1 = 120.7, ArchX0 = -9.4, ArchX1 = 4.4, ArchSill = 3.2, ArchTop = 26;

        // ------------------------------------------------------------------ ⑦ the altar

        // From the altar's foot (AltarZ0 .. StairsZ0; before it an apron out to where the way over ends, square to it) the altar
        // steps to the exit platform, the crown canopy over it at ArchZ, the gate in the north wall.
        public const double AltarX = BridgeX1, AltarZ0 = 124.1, StairsZ0 = 126.7, StairsZ1 = 132.7, AltarHalf = 5, PlatformHalf = 6, AltarRoomHalf = 7,
                            ArchZ = 137.7, ArchHalf = 4, ArchTall = 6;
        public const double ExitX = AltarX, ExitZ = 141.7, GateHalf = 4, GateTall = 6;
        public static double StairsSlopeDegrees => Math.Atan2(ExitY - AltarY, StairsZ1 - StairsZ0) * Rad;

        // ------------------------------------------------------------------ checkpoints

        // CP0 the entry balcony, CP1 and CP2 the east and the west landing at the stairs' feet (v6, v8; whom the angel's jet throws up
        // never comes by them: only a higher number counts), CP3 the terrace before the doors, CP4 the porch at the chute's mouth (v5:
        // whoever drops into an empty socket begins there again), CP5 the nave before the organ, CP6 the organ's walk (facing down the
        // trumpets), CP7 the west gallery (facing the light), CP8 the island half way over the bridge of light, CP9 the east gallery,
        // CP10 the altar's foot. Each one's
        // trigger covers the floor given in its own frame (right0 .. right1 across its way, on0 .. on1 along it); the island's reaches
        // across the whole bridge, so whoever runs past beside it has come half way too.
        public static readonly double[] CheckpointX = { 0, FontX + LandingMid * Sin(90 + LandingYaw), FontX - LandingMid * Sin(90 + LandingYaw), 0, ChuteX + PorchBefore * Diagonal, -14.2, -25.2, -27, LightX0 + 18 * Diagonal, 1.2, AltarX },
                                        CheckpointY = { Ground, LandingY, LandingY, LoftY, LoftY, NaveY, LedgeY, GalleryY, GalleryY - PaneUnder, GalleryY, AltarY },
                                        CheckpointZ = { 3, FontZ + LandingMid * Cos(90 + LandingYaw), FontZ + LandingMid * Cos(90 + LandingYaw), 40.6, ChuteZ - PorchBefore * Diagonal, 79.7, LedgeWalkMid, 62.7, LightZ0 + 18 * Diagonal, 88.3, 125.5 },
                                        CheckpointYaw = { 0, LandingYaw, -LandingYaw, 0, ChuteYaw, -20, 180, 90, LightYaw, -22.62, 0 },
                                        CheckpointWidth = { 12, 4.6, 4.6, 10, 8, 6, 6, 9, 4, 6, 10 };
        public static readonly double[] CheckpointRight0 = { -6, -2.8, -2.4, -6.8, -ChuteHalf, -7, -5, -6.5, -LightHalf, -5.2, -5 }, CheckpointRight1 = { 6, 2.4, 2.8, 6.8, ChuteHalf, 7, 4, 11.6, LightHalf, 6, 5 },
                                        CheckpointOn0 = { -3, -3.6, -3.6, -2.2, -1.8, -4, -.7, -2, -2, -.5, -1.4 }, CheckpointOn1 = { 3, 3.1, 3.1, 2.6, 1.9, 4, .75, 2, 2, 3.4, 1.2 };
        const double PorchBefore = 2.2;                                     // CP4, before the chute's mouth
        const double LedgeWalkMid = OrganZ - OrganHalf - LedgeWalk / 2;      // the middle of the organ's walk
        const double Diagonal = .70710678118654752;   // a metre along a 45 degree way, on either axis
        // CP8's spots stand on the light's island, not on a floor of the building.
        public const int IslandCheckpoint = 8;

        // ------------------------------------------------------------------ the route and the beats

        // The progress route, one way for both teams: from the entry straight over the font and up to the terrace - down the middle of the
        // court, for one goes round it and up on either side, and both sides are to count alike (who is as far north is as far
        // on) -, through the middle door, down the chute's middle, up the organ's keyboards, over its trumpets, along the west gallery, up
        // the bridge of light on its right side (the panes of that side make an unbroken row), the east gallery, over the
        // crossing, the altar.
        public static readonly double[] RouteX, RouteY, RouteZ;
        // Each leg's beat (leg i runs from point i to point i + 1).
        public static readonly int[] RouteLeg;

        public const int BeatFont = 0, BeatStair = 1, BeatDrums = 2, BeatChute = 3, BeatKeys = 4, BeatTrumpets = 5, BeatWest = 6, BeatLight = 7, BeatEast = 8,
                         BeatCensers = 9, BeatAltar = 10;
        public static readonly string[] BeatLabel = { "세례반 소용돌이", "물 층계", "예배당의 세 문", "봉헌초 핀볼", "오르간 1막 · 건반 세 단", "오르간 2막 · 나팔관",
                                                      "서쪽 회랑", "장미창 빛다리", "동쪽 회랑", "흔들리는 향로", "왕관 제단" };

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
            void On(int beat, Turned frame, double right, double on, double py)
            {
                frame.To(right, on, out double px, out double pz);
                To(beat, px, py, pz);
            }
            To(BeatFont, 0, Ground, 0);
            To(BeatFont, 0, Ground, BalconyZ1 - .4);
            To(BeatFont, 0, DishTop, FontZ - WideR);
            To(BeatFont, 0, DishTop, FontZ + StairMid * Cos(StairA0));
            To(BeatStair, 0, LoftY, FontZ + StairMid * Cos(StairA1));
            To(BeatDrums, 0, LoftY, FacadeZ - 1);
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
            To(BeatWest, -27, GalleryY, LightZ0);
            On(BeatLight, LightFrame, 3, 0, GalleryY);
            On(BeatLight, LightFrame, 3, 31, GalleryY);
            On(BeatLight, LightFrame, 1, 34, GalleryY);
            On(BeatLight, LightFrame, 0, LightLong, GalleryY);
            To(BeatEast, 1.2, GalleryY, 88.3);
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

        // The beats' boxes (a beat may have more than one), first match wins. The stairs': the landing and the lower half, then from where
        // it is over the dishes' riders the rest of it, either side.
        public static readonly int[] BoxBeat = { BeatDrums, BeatStair, BeatStair, BeatStair, BeatStair, BeatFont, BeatWest, BeatKeys, BeatTrumpets, BeatEast, BeatLight, BeatChute, BeatKeys, BeatAltar, BeatCensers };
        public static readonly double[] BoxX0 = { -9.2, 15.2, 6.9, -22.7, -22.7, -22.7, NaveX0, NaveX0, NaveX0, -2.6, GalleryX1, -20.4, NaveX0, -19, BelfryX0 },
                                        BoxX1 = { 9.2, 22.7, 22.7, -15.2, -6.9, 22.7, GalleryX1, OrganX + .3, PitX1, NaveX1, NaveX1, LoftHalf, NaveX1, -5, BelfryX1 },
                                        BoxY0 = { LoftY - .3, LandingY - .1, 1.2, LandingY - .1, 1.2, -3, GalleryY - .3, NaveY - 1, NaveY, GalleryY - .5, GalleryY - 1.6, NaveY - 1, NaveY - 1, AltarY - 1, GalleryY - 9 },
                                        BoxY1 = { LoftY + 5, 10, 10, 10, 10, 12, GalleryY + 6, LedgeY + 4, GalleryY + 4, GalleryY + 6, GalleryY + 6, LoftY + 3, GalleryY - 2, ExitY + 8, AltarY + 12 },
                                        BoxZ0 = { 38.2, 16.4, 25, 16.4, 25, 0, NaveZ0, OrganZ - OrganHalf - LedgeWalk, GalleryZ1, 85.7, NaveZ0, 47.7, NaveZ0, BridgeZ1 - CenserLedge - .3, 85.7 },
                                        BoxZ1 = { 51.2, FacadeZ, FacadeZ, FacadeZ, FacadeZ, FacadeZ, GalleryZ1, NaveZ1, OrganZ - OrganHalf - LedgeWalk, 95.8, 91.7, 73.7, NaveZ1, ExitZ, AltarZ0 + 2 };

        // The beat a section point is in, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BoxBeat.Length; i++)
                if (x >= BoxX0[i] && x <= BoxX1[i] && y >= BoxY0[i] && y <= BoxY1[i] && z >= BoxZ0[i] && z <= BoxZ1[i]) return BoxBeat[i];
            return -1;
        }
    }
}

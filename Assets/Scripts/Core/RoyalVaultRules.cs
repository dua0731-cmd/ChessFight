using System;

namespace ChessFight.Network
{
    // The Royal Vault, R927: spec v5 (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md, "the 2:30 vault": the c4 layout, the v4
    // devices and Act 3 "the Royal Mint") over spec v3's concept-art rework (PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md) of R725's grey-box
    // draft for the late obstacle slot (slot 5's drafts, after the observatory). The layout the builder places by, the timing of
    // every machine and the look-ahead queries the cues, validators and bots ask, worked out from numbers alone so every PC moves
    // the vault alike from the shared obstacle clock and the Core tests check it without Unity. The builder, the components, the
    // validators and the bots read these names and never retype a number.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. Entry (0, 0, 0) in the middle of the 12 m
    //           threshold, exit (ExitX, ExitY, ExitZ), exit yaw 0. Tiers Ground 0, Gallery 4, Roof 8 (RoofHigh 8.5), Terrace 6,
    //           Mint 8, Finale 12.
    //   flow    the forecourt; fork 1 (the coin stacks, their last rows on pistons and a gold key swinging across them, near and
    //           hard | the low path's backward belt under the lifting bars, then the vault-door leaves, far and easy); J1; fork
    //           2 at J1 as the art draws it (the dial walkway's knock-off hammers, a climb up a chest of drawers and the roof's
    //           drawers, near and hard | a backward bridge belt, the crown press court, the leaf strip, a stair and the east
    //           gallery's rolls, far and easy), both merging on the terrace; fork 3 over the chasm (three tipping chandeliers,
    //           near and hard | two treasure carts, far and easy) onto the mint landing; the coin chute ramp and its rolls, the
    //           minting line's stamp dies, the scale pans up to the balcony, the round vault door, the chess trap board, a level
    //           runout, the open "7" arch and the exit.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. A machine's phase is added to the clock,
    //           Wrap(t + phase): a positive phase makes that machine's events happen earlier.
    //   cues    one look for every gameplay cue (Cue): Off hidden, Go green ("go now"), Warn red blinking at 4 Hz ("about to
    //           move"), Stop red ("moving or occupied").
    // Trapezoid motions reuse SortingYardRules.Profile, the rolls the grand stair's RollingSchedule. The movement numbers (run,
    // sprint, jump, climb) are the Pawn Rush pawn's; the piece multipliers are ChessPieces'.
    public static class RoyalVaultRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        // ------------------------------------------------------------------ frame, tiers and the shell (section frame, metres)

        public const double Ground = 0, Gallery = 4, Roof = 8, RoofHigh = 8.5, Terrace = 6, Mint = 8, Finale = 12;
        public const double ExitX = 0, ExitY = Finale, ExitZ = 216, StartX = 0, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, BodyHalf = 0.3;
        // The hall: walls WallThick thick outside x HallX0..HallX1 from PitBottom to ShellTop; the south wall (z 0..SouthWallZ1)
        // beside the 12 m entry (|x| > EntryHalf), under a lintel from EntryLintelY (the Mid corridor's lid); the north wall
        // (from NorthWallZ0) beside the mint hall (|x| > MintHallHalf). The mint hall (v5 4): stone walls MintHallHalf..+WallThick
        // either side from NorthWallZ0 to the door wall (DoorWallZ0) up to MintHallTop; from there the corridor of the board and
        // the runout, its walls CorridorHalf..+WallThick from the floor (Finale) to BoardWallTop beside the board and to
        // RunoutWallTop beside the runout (the exit floor and the Late corridor's 7.5 m lid). Nothing solid outside z 0..ExitZ but
        // the south walls.
        public const double HallX0 = -22, HallX1 = 26, WallThick = 0.6, EntryHalf = 6, SouthWallZ1 = 0.6, NorthWallZ0 = 144,
                            ShellTop = 30, EntryLintelY = 6.5, MintHallHalf = 8, MintHallTop = 20, CorridorHalf = 6,
                            RunoutWallTop = Finale + 7.5;
        // The pit: a fall ends in the kill volume (x HallX0..HallX1, y KillY0..KillY1, z KillZ0..KillZ1) and respawns after
        // KillRespawnSeconds (KillVolume's default); the board has its own right under its tiles (x BoardX0..BoardX1, y
        // BoardKillY0..BoardKillY1, z BoardZ0..BoardZ1) for a quick respawn at CP9; a catch-all lies at CatchY0..PitBottom.
        // Deep-vault dressing is colliderless pictures under DressingTop, its floor picture at DeepFloorY, and nothing flat within
        // ClearBelow under a path.
        public const double KillY0 = -8, KillY1 = -4, KillZ0 = SouthWallZ1, KillZ1 = BoardZ0, KillRespawnSeconds = 1.5,
                            BoardKillY0 = 7, BoardKillY1 = 8, PitBottom = -40, CatchY0 = -42, DressingTop = -8, DeepFloorY = -30,
                            ClearBelow = 12;
        // A rail is a 1.2 m NoClimb rail 0.3 m thick, standing just outside the floor edge it guards. R927 (v5 S-F2): every rail
        // wears a NoClimb ridge cap - a square bar of side RailCapSide turned 45 deg about the rail's long axis, centred on the
        // top's middle line (a sloped rail's along its slope) - so no rail top is a flat 0.3 m path. RailCapSide is RailThick /
        // sqrt 2: the cap's half diagonal is the rail's half thickness, so its side corners lie on the top's corners and it
        // overhangs nothing (at 0.3 a side it stood 0.06 m proud of both faces - into the crown press's headroom over the court's
        // rails and into the hop slot beside its wall).
        public const double RailTall = 1.2, RailThick = 0.3, RailCapSide = 0.21213;
        // Stairs: risers of StairRiser on treads of StairTread (18.4 deg, under the 19.5 deg rule).
        public const double StairRiser = 0.25, StairTread = 0.75;

        // ------------------------------------------------------------------ layout, beat by beat (spec v3 section 2, c4, v5)

        // 2.1 Forecourt (CP0): the floor, the sill under the entry (|x| <= EntryHalf, z 0..ForecourtZ0), the king carpet picture
        // and CP0's reach box across the entry (|x| <= EntryReachHalf, y EntryReachY0..Y1, z ForecourtZ0..EntryReachZ1). The north
        // edge is open for the coin take-offs (|x -+ TowerLaneX| <= TowerTakeoffHalf) and the low path, railed elsewhere.
        public const double ForecourtX0 = HallX0, ForecourtX1 = 8, ForecourtZ0 = SouthWallZ1, ForecourtZ1 = 18;
        public const double CarpetHalf = 5, CarpetZ0 = 4, CarpetZ1 = 12;
        public const double EntryReachHalf = 14, EntryReachY0 = 0.3, EntryReachY1 = 3, EntryReachZ1 = 2.6;

        // 2.3 Low path (safe fork 1): the forecourt's west part carried on between the hall wall and a rail at LowPathX1, then
        // stair 1 up to J1's wing. R927 (v5 3.3): its first stretch, z LowBeltZ0..LowBeltZ1 under the lifting bars, is a backward
        // belt (BeltLow) ending 1.5 m before door 1's hinge line.
        public const double LowPathX0 = HallX0, LowPathX1 = -16, LowPathZ0 = ForecourtZ1, LowPathZ1 = 41.5;
        public const double LowPathX = (LowPathX0 + LowPathX1) / 2;   // -19, its middle line
        public const double LowBeltZ0 = LowPathZ0, LowBeltZ1 = 29.5;
        public const double Stair1Z0 = LowPathZ1, Stair1Z1 = 53.5;   // 16 risers, 0 -> 4

        // 2.4 J1, the merge and fork 2 (CP2): the main slab and the wing over the stair's top. Openings: the coin landings on the
        // south edge (|x -+ TowerLaneX| <= J1LandingHalf), the stair on the wing's south edge, the walkway's mouth on the north
        // edge (x WalkX0..WalkX1), the bridge's mouth on the east edge (z BridgeZ0..BridgeZ1). Crown circle picture J1Circle*.
        // R927 (v5 B-G3): J1's west edge is railed over stair 1's rail, a full RailTall above J1.
        public const double J1X0 = -16, J1X1 = 10, J1Z0 = 48.7, J1Z1 = 58.7, WingX0 = HallX0, WingX1 = J1X0, WingZ0 = Stair1Z1, WingZ1 = J1Z1;
        public const double J1CircleX = 0, J1CircleZ = 54, J1CircleDiameter = 6;

        // 2.5 Dial walkway (risky): no rails; the dials (pictures riding the hammers' Spinner roots) beside its west edge.
        public const double WalkX0 = -3, WalkX1 = 3, WalkZ0 = J1Z1, WalkZ1 = 81.0;
        public const double DialX = WalkX0 - 1, DialDiameter = 7, DialThick = 0.8;

        // 2.6 The climb landing (CP3) and vault block V1, solid from VaultBlockBottom to Roof; the climb face is V13's.
        public const double LandingZ0 = WalkZ1, LandingZ1 = 87;
        public const double V1X0 = WalkX0 - 2, V1X1 = WalkX1 + 2, V1Z0 = LandingZ1, V1Z1 = 103, VaultBlockBottom = 3;

        // 2.7 The roof: V1's top is the apron (all of V1 to ApronZ1) and the ledge west of the cabinet (x ShelfX0..ShelfX1, the
        // roof drawers' V08), its west edge open over the pit; the apron's east edge is railed. The hop: a pit slot z HopZ0..HopZ1
        // across V1's width, then V2 at RoofHigh (CP4, c4: a sweep off the ledge respawns at CP3 and climbs again) with the crown
        // chest on it; V2's north edge is the drop opening (x DropX0..DropX1, a gold lip), railed east of it; its west edge is
        // open, its east edge railed.
        public const double ApronZ1 = 91.4, CabinetX0 = V1X0 + 4, CabinetX1 = V1X1, CabinetZ0 = ApronZ1, CabinetZ1 = V1Z1, CabinetTop = 11.6;
        public const double HopZ0 = V1Z1, HopZ1 = 103.85;
        public const double V2X0 = V1X0, V2X1 = V1X1, V2Z0 = HopZ1, V2Z1 = 109;
        public const double ChestX0 = V2X1 - 4, ChestX1 = V2X1, ChestZ0 = 104.5, ChestZ1 = 108.5, ChestTop = 10.5;
        public const double DropX0 = V2X0, DropX1 = ChestX0;

        // 2.8 The bridge (belt 0, railed both sides) and the crown press court (CP5, CP6): rails on the court's west edge (open for
        // the bridge), east and south. The press (V05) hangs from a gantry picture (beam GantryBeamY0..Y1, posts outside the rails
        // at the band's corners) over a round medallion picture.
        public const double BridgeX0 = J1X1, BridgeX1 = 16, BridgeZ0 = J1Z0, BridgeZ1 = J1Z0 + 3;
        public const double CourtX0 = BridgeX1, CourtX1 = 24, CourtZ0 = J1Z0, CourtZ1 = 67;
        public const double GantryBeamY0 = 15.5, GantryBeamY1 = 16.5, MedallionDiameter = 8;

        // 2.9 The leaf strip: west leaves | belt 1 | east leaves, rails at StripX0 - RailThick..StripX0 and StripX1..+RailThick;
        // landing 2 (railed east and west) and stair 2 (railed both sides) up to the terrace.
        public const double StripX0 = CourtX0, StripX1 = CourtX1, StripZ0 = CourtZ1, StripZ1 = 91, StripBeltX0 = 19, StripBeltX1 = 21;
        public const double Landing2X0 = StripX0, Landing2X1 = HallX1 - RailThick, Landing2Z0 = StripZ1, Landing2Z1 = 95;
        public const double Stair2Z0 = Landing2Z1, Stair2Z1 = 101, Stair2X0 = Landing2X1 - 6, Stair2X1 = Landing2X1;   // 8 risers, 4 -> 6
        // The east gallery: stair 2's top carried on along the hall's east wall (x Stair2X0..Stair2X1) at the terrace tier to GalleryZ1,
        // where it opens onto the terrace's north band; railed on its west side (the pit beside V2) and against the wall. Its rolls
        // are V15's.
        public const double GalleryZ1 = 113;

        // 2.10 The terrace (CP7) in two parts (east, and west under the drop): the merge of fork 2 and the start of fork 3. Rails:
        // the south edge (x TerraceX0..Landing2X0 at TerraceZ0), the hop slot's mouth a wall from the terrace's underside to
        // RoofHigh + RailTall with no flat top inside the slot (v5 B-G4), the west and east edges, and the north edge (TerraceZ1)
        // but for fork 3's launch lip (x ChandelierLipX0..X1, a gold lip) and the two cart docks (CartX0..CartX1). V1's and V2's
        // east faces are NoClimb walls above it. The scales-and-chest balcony picture stands at the west end (TerraceBalcony*).
        public const double TerraceX0 = V1X1, TerraceX1 = Landing2X1, TerraceZ0 = GalleryZ1, TerraceZ1 = 121;
        public const double TerraceWestX0 = -16, TerraceWestZ0 = V2Z1;
        public const double TerraceBalconyX0 = TerraceWestX0, TerraceBalconyX1 = -11, TerraceBalconyZ0 = 114, TerraceBalconyZ1 = TerraceZ1;

        // v5 4.1 Fork 3: the chasm z ChasmZ0..ChasmZ1 over the hall's width is open pit (falls respawn at CP7), crossed on the
        // chandeliers (V16, from the launch lip) or the carts (V17, from their docks).
        public const double ChasmZ0 = TerraceZ1, ChasmZ1 = 136.8, ChandelierLipX0 = -10, ChandelierLipX1 = -6;

        // v5 4.4 The mint landing (CP8), fork 3's merge: railed on its west and north edges but for the ramp's mouth (x
        // RampX0..RampX1); its south edge is the chasm's, open for the chandeliers' and the carts' landings.
        public const double MintLandingX0 = -16, MintLandingX1 = Landing2X1, MintLandingZ0 = ChasmZ1, MintLandingZ1 = NorthWallZ0;

        // v5 4.5 The coin chute ramp: a walking slope from Terrace to Mint between ridge-capped rails (its rolls are V15's), then
        // the top landing (x RampTopX0..RampTopX1, z RampZ1..MintLineZ0).
        public const double RampX0 = -4, RampX1 = 4, RampZ0 = MintLandingZ1, RampZ1 = 156, RampTopX0 = -6, RampTopX1 = 6;

        // v5 4.6 The minting line (V18's dies), walls MintLineX0 - WallThick..MintLineX0 and MintLineX1..+WallThick from Mint to
        // MintLineWallTop.
        public const double MintLineX0 = -6, MintLineX1 = 6, MintLineZ0 = 158, MintLineZ1 = 176, MintLineWallTop = 14;

        // v5 4.7 The scale room at Mint (V19's pans), its walls the mint hall's.
        public const double ScaleRoomX0 = -MintHallHalf, ScaleRoomX1 = MintHallHalf, ScaleRoomZ0 = MintLineZ1, ScaleRoomZ1 = BalconyZ0;

        // v5 4.8 The balcony (CP9) at Finale, railed on its south edge but for the two pans' landings (|x -+ PanX| <=
        // PanLandingHalf), and the door wall across the hall (x BalconyX0..BalconyX1, z DoorWallZ0..DoorWallZ1, Finale..MintHallTop,
        // NoClimb) round the round vault door (V10').
        public const double BalconyX0 = -MintHallHalf, BalconyX1 = MintHallHalf, BalconyZ0 = 182.5, BalconyZ1 = DoorWallZ0,
                            DoorWallZ0 = 187, DoorWallZ1 = 188;

        // v5 4.10 The runout after the board (V20), the arch (piers RunoutHalf..ArchPierX1 either side, lintel ArchLintelY0..Y1, "7"
        // on it - an opening 12 m wide and 6 m tall), the 4 m level and the exit: R690's ending, at Finale.
        public const double RunoutHalf = CorridorHalf, RunoutZ0 = BoardZ1, ArchZ0 = 211.4, ArchZ1 = 212.0, ArchPierX1 = 7,
                            ArchLintelY0 = Finale + 6, ArchLintelY1 = Finale + 7.5;

        // The metres walked along each stair and the ramp, and the ramp's slope (9.46 deg, a walking slope under 19.5 deg).
        public static double Stair1Walk => Hyp(Stair1Z1 - Stair1Z0, Gallery - Ground);   // 12.65
        public static double Stair2Walk => Hyp(Stair2Z1 - Stair2Z0, Terrace - Gallery);   // 6.32
        public static double RampWalk => Hyp(RampZ1 - RampZ0, Mint - Terrace);           // 12.17
        public static double RampDegrees => Math.Atan((Mint - Terrace) / (RampZ1 - RampZ0)) * 180 / Math.PI;

        // ------------------------------------------------------------------ checkpoints

        // CP0..CP9 (the round makes them 400..409): the ground point of each (its respawn spot) and its trigger. D12 (spec v3, kept):
        // a checkpoint before a fork is numbered below those inside it, a risky branch's below the safe branch's, a merge's above
        // them - before fork 2 0..2, its risky branch 3..4, its safe branch 5..6, its merge 7 (fork 3's start too: fork 3's
        // branches have none, their falls respawn at CP7), fork 3's merge 8 (the mint landing), the balcony 9. R927 (v5 S-N1): the
        // stuck-back (StuckWatch.Back, through SteamPawnRushLink.Unstuck) offers the highest-numbered checkpoint the pawn has
        // reached that is not ahead of where it stands along the progress path, or - where the course cannot measure it,
        // outside the beats - the nearest one it has reached. CP1 (the coins' rest) is fork 1's risky branch; the low path has
        // none (nothing there to fall from). A box size of 0 means the trigger covers the whole floor the point stands on
        // (CourseBuilder.CoverFloor: CP0 the forecourt with the entry reach box too, CP2 J1's slab and wing, CP3 the landing, CP4
        // V2, CP8 the mint landing, CP9 the balcony); otherwise a CheckpointBoxTall box that size centred on the point (CP1 inside
        // the rest pair's tops, CP5 south of the press band, CP6 north of it before the leaves, CP7 on the terrace's clear floor).
        // R927 (v5 B-G2): CP1's box 4.4 -> 2.36 deep, inside the rest pair's 2.37 m neck, so a hop that falls short of the rest
        // and drops past its edge no longer passes it.
        public static readonly double[] CheckpointX =
            { 0, 0, (J1X0 + J1X1) / 2, HammerAxleX, (DropX0 + DropX1) / 2, PressX, PressX, 4, 0, 0 };
        public static readonly double[] CheckpointY =
            { Ground, TowerStep * TowerRest, Gallery, Gallery, RoofHigh, Gallery, Gallery, Terrace, Terrace, Finale };
        public static readonly double[] CheckpointZ =
            { 9, 34.10, (J1Z0 + J1Z1) / 2, (LandingZ0 + LandingZ1) / 2, (V2Z0 + V2Z1) / 2, 52, 65, 117, 140, 184.5 };
        public static readonly double[] CheckpointBoxX = { 0, 8.8, 0, 0, 0, 8, 8, 28, 0, 0 },
                                        CheckpointBoxZ = { 0, 2.36, 0, 0, 0, 4, 4, 6, 0, 0 };
        public const double CheckpointBoxTall = 3;

        // ------------------------------------------------------------------ beats

        // The twenty beats (spec v5 section 5), first match wins, min.y near the floor for RoundPrewarm. BeatName is the spec's key
        // (bot reports, CSV columns), BeatLabel the HUD's words ("N place" as the other maps); the box is inclusive like
        // SectionBeat. The stair's box takes in the east gallery, the balcony's the door wall.
        public const int BeatForecourt = 0, BeatCoins = 1, BeatLowPath = 2, BeatJ1 = 3, BeatWalkway = 4, BeatClimb = 5, BeatRoof = 6,
                         BeatCourt = 7, BeatStrip = 8, BeatStair = 9, BeatTerrace = 10, BeatChandeliers = 11, BeatCarts = 12,
                         BeatMintLanding = 13, BeatRamp = 14, BeatMintLine = 15, BeatScales = 16, BeatBalcony = 17, BeatBoard = 18,
                         BeatRunout = 19;
        public static readonly string[] BeatName =
        {
            "forecourt", "coins", "lowpath", "j1", "walkway", "climb", "roof", "court", "strip", "stair", "terrace",
            "chandeliers", "carts", "mintlanding", "ramp", "mintline", "scales", "balcony", "board", "runout",
        };
        public static readonly string[] BeatLabel =
        {
            "0 앞뜰", "1 금화 더미", "1 금고 회랑", "J1 둘째 갈림", "2 체스 시계 길", "2 서랍장 벽", "2 금고 지붕",
            "2 왕관 프레스 마당", "2 파일 바꾸기 판", "2 계단 · 동쪽 회랑", "J2 셋째 갈림", "3 샹들리에", "3 보물 수레",
            "4 조폐소 마루", "4 금화 비탈길", "4 주화 압인 라인", "4 황금 저울", "5 원형 금고문", "5 체스 함정판", "6 7랭크 아치",
        };
        public static readonly double[] BeatX0 =
        {
            -22, -4.8, -22, -22, WalkX0, WalkX0, V1X0, J1X1, StripX0 - RailThick, StripX0 - RailThick, TerraceWestX0,
            -12, 7, MintLandingX0, RampX0 - RailThick, MintLineX0, ScaleRoomX0, BalconyX0, BoardX0, -RunoutHalf,
        };
        public static readonly double[] BeatY0 = { -1, -1, -1, 3, 3, 3, 7, 3, 3, 3, 5, 4, 5, 5, 5, 7, 7, 11, 11, 11 };
        public static readonly double[] BeatZ0 =
        {
            0, 18, 18, 48.7, 58.7, 81, 87, J1Z0 - RailThick, 67, 91, 101,
            ChasmZ0, ChasmZ0, MintLandingZ0, RampZ0, RampZ1, ScaleRoomZ0, BalconyZ0, BoardZ0, RunoutZ0,
        };
        public static readonly double[] BeatX1 =
        {
            8, 4.8, -16, J1X1, WalkX1, WalkX1, V1X1, CourtX1 + RailThick, StripX1 + RailThick, HallX1, HallX1,
            -4, 20, HallX1, RampX1 + RailThick, MintLineX1, ScaleRoomX1, BalconyX1, BoardX1, RunoutHalf,
        };
        public static readonly double[] BeatY1 = { 6, 6, 8, 10, 12, 8.6, 12, 17, 10, 10, 12, 12, 12, 12, 11, 14, 14, 18, 18, RunoutWallTop };
        public static readonly double[] BeatZ1 =
        {
            18, 48.7, 53.5, 58.7, 81, 87.6, 109, 67, 91, GalleryZ1, TerraceZ1,
            ChasmZ1, ChasmZ1, MintLandingZ1, RampZ1, MintLineZ1, ScaleRoomZ1, DoorWallZ1, BoardZ1, ExitZ,
        };

        // The first beat holding the point, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatName.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }

        // ------------------------------------------------------------------ the progress path

        // P0..P31, one route for both teams (white = black) up the vault's middle: the east coin lane, J1, the walkway, the climb
        // (a vertical leg), the roof, the hop, the drop (a vertical leg), the terrace, the chasm's spine (P22-P23: no floor under
        // it, between the chandeliers and the carts), the mint landing, the ramp, the minting line and the scale room, up the
        // pans' side (a vertical leg), the balcony, the doorway, the board and the runout. RouteLeg[i] is the beat of the leg from
        // Pi to Pi+1 (ProgressPath's "section of the leg that starts at each point"). About 230 m; off the chasm's spine the widest
        // gap is the hop's 0.85 m. P3..P9 stand on the rows' tops (TowerTop, TowerZ: the Core test holds them to it), P19..P21 on
        // the drop opening's middle line. Every branch's walking line projects onto it in z order (RouteAlong, as ProgressPath).
        // R927 (v5 5): the pans' vertical leg stands at the balcony's edge (z BalconyZ0, P27-P28), not under the pans' middle (z
        // PanZ): from there the leg on to the doorway ran 2.5 m over nothing (the pans stand either side of the middle line).
        // The board's leg ends on file e's middle (P30, BoardSquareX(5)), not at x 0: that is the 2 cm seam between files d and
        // e, where SectionValidator's one ray down finds no tile and measured rank 1 to rank 8 as a 9 m gap. The doorway's P29
        // stays at x 0 (its sill is flat only within 0.48 m of the middle); the leg is over file e from rank 2 on.
        public static readonly double[] RouteX =
        {
            0, 0, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX,
            HammerAxleX, HammerAxleX, HammerAxleX, HammerAxleX, HammerAxleX, ShelfX, ShelfX, ShelfX,
            (DropX0 + DropX1) / 2, (DropX0 + DropX1) / 2, (DropX0 + DropX1) / 2, 0, 0, 0, 0, 0, 0, 0, 0, BoardSquareX(5), ExitX,
        };
        public static readonly double[] RouteY =
        {
            Ground, Ground, Ground, .5, 1, 1.5, 2, 2.5, 3, 3.5, Gallery, Gallery, Gallery, Gallery, Roof, Roof, Roof, Roof,
            RoofHigh, RoofHigh, RoofHigh, Terrace, Terrace, Terrace, Terrace, Mint, Mint, Mint, Finale, Finale, Finale, ExitY,
        };
        public static readonly double[] RouteZ =
        {
            0, 9, 17.6, 20.65, 25.0, 29.15, 34.10, 38.95, 42.75, 46.45, 49.3, WalkZ0, WalkZ1, ClimbStandZ, ClimbStandZ, (V1Z0 + ApronZ1) / 2,
            ShelfZ0, HopZ0, 104.3, 108.8, 109.6, 109.6, 115, ChasmZ1, MintLandingZ1, RampZ1, ScaleRoomZ0, BalconyZ0, BalconyZ0,
            DoorZ, BoardZ1, ExitZ,
        };
        public static readonly int[] RouteLeg =
        {
            BeatForecourt, BeatForecourt,
            BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins,
            BeatJ1, BeatWalkway, BeatClimb, BeatClimb,
            BeatRoof, BeatRoof, BeatRoof, BeatRoof, BeatRoof, BeatRoof,
            BeatTerrace, BeatTerrace, BeatTerrace,
            BeatMintLanding, BeatRamp, BeatMintLine, BeatScales, BeatScales, BeatBalcony, BeatBoard, BeatRunout,
        };
        // The leg over the chasm (P22-P23): the spine between fork 3's branches, with no floor under it.
        public const int RouteChasmLeg = 22;

        // Metres along the route to its point nearest (x, y, z) - ProgressPath.Along's rule, in double - and the leg it lies on.
        public static double RouteAlong(double x, double y, double z, out int leg)
        {
            double best = double.MaxValue, at = 0, walked = 0;
            leg = 0;
            for (int i = 1; i < RouteX.Length; i++)
            {
                double ax = RouteX[i - 1], ay = RouteY[i - 1], az = RouteZ[i - 1];
                double dx = RouteX[i] - ax, dy = RouteY[i] - ay, dz = RouteZ[i] - az, len2 = dx * dx + dy * dy + dz * dz, len = Math.Sqrt(len2);
                double f = len > 1e-4 ? Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy + (z - az) * dz) / len2)) : 0;
                double ex = ax + dx * f - x, ey = ay + dy * f - y, ez = az + dz * f - z, d = ex * ex + ey * ey + ez * ez;
                if (d < best)
                {
                    best = d;
                    at = walked + len * f;
                    leg = i - 1;
                }
                walked += len;
            }
            return at;
        }

        public static double RouteAlong(double x, double y, double z) => RouteAlong(x, y, z, out _);

        // The route's length.
        public static double RouteLength
        {
            get
            {
                double total = 0;
                for (int i = 1; i < RouteX.Length; i++)
                {
                    double dx = RouteX[i] - RouteX[i - 1], dy = RouteY[i] - RouteY[i - 1], dz = RouteZ[i] - RouteZ[i - 1];
                    total += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                }
                return total;
            }
        }

        // ------------------------------------------------------------------ shared maths and the Pawn Rush pawn

        // `t` wrapped into [0, p), negative times too.
        public static double Wrap(double t, double p)
        {
            double u = t % p;
            return u < 0 ? u + p : u;
        }

        // Smoothstep of u clamped to 0..1.
        public static double Smooth(double u)
        {
            u = u < 0 ? 0 : u > 1 ? 1 : u;
            return u * u * (3 - 2 * u);
        }

        static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

        static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;

        // The Warn blink: 4 Hz, the same on every PC.
        public static bool Blink(double t) => ((long)Math.Floor(t * 8.0) & 1) == 0;

        // The Pawn Rush jump and fall (PawnRushPhysicsParams: 4.9 m/s up, gravity x1.4 rising, x1.61 falling), and a landing:
        // a floor hit counts the speed along its normal divided by sqrt(1.4 x 1.15) (RagdollPawn.PawnRushLandingImpact), the
        // speed of the same drop under plain gravity, and LandingKnockdown of it floors the pawn. GetUpSeconds: a Pawn Rush pawn
        // stands and settles in 0.2 s after a knockdown (getUpBlendTime and upSettleTime, 0.1 each).
        public const double Gravity = 9.81, RiseGravity = Gravity * 1.4, FallGravity = RiseGravity * 1.15, JumpUpSpeed = 4.9,
                            LandingKnockdown = 9, GetUpSeconds = 0.2;

        // Seconds in the air landing on a top dh higher.
        public static double JumpAirSeconds(double dh)
        {
            const double g = RiseGravity, gf = FallGravity, v = JumpUpSpeed;
            double apex = v * v / (2 * g);
            return v / g + Math.Sqrt(2 * Math.Max(0, apex - dh) / gf);   // 0.574 onto +0.5
        }

        // How high a jump lifts the feet: 0.874 m, so no top two steps up can be reached.
        public static double JumpApex => JumpUpSpeed * JumpUpSpeed / (2 * RiseGravity);

        // The feet's height over where they took off, s seconds into a jump that left at `up` m/s.
        public static double JumpFeet(double s, double up)
        {
            double top = up / RiseGravity;
            if (s <= top) return up * s - RiseGravity * s * s / 2;
            double d = s - top;
            return up * up / (2 * RiseGravity) - FallGravity * d * d / 2;
        }

        // Seconds to fall `drop` metres off an edge, and the landing's speed as the knockdown judges it (under LandingKnockdown:
        // the pawn lands on its feet).
        public static double FallSeconds(double drop) => Math.Sqrt(2 * Math.Max(0, drop) / FallGravity);

        public static double LandingImpact(double drop) => Math.Sqrt(2 * Gravity * Math.Max(0, drop));

        // The king's run (ChessPieces: Move 0.8, the slowest piece that jumps) and how far it carries onto a TowerStep higher
        // top: 2.0 m/s, 1.149 m. Every take-off edge and landing opening is sized so the king makes it from anywhere in it.
        public static double KingRunSpeed => ChessPieces.Stats(PieceKind.King).Move * RunSpeed;

        public static double KingReach => KingRunSpeed * JumpAirSeconds(TowerStep);

        // ------------------------------------------------------------------ V01 coin stacks (risky fork 1)

        // Two lanes at x +-TowerLaneX of TowerCount rows of ridged stacks (standing up from KillY1, NoClimb, CourseFloor tops)
        // between the forecourt's edge (TowerFieldZ0) and J1 (TowerFieldZ1), one TowerStep higher per row; J1 is the eighth step.
        // The edge gap along the lane line is TowerGap everywhere; the diameters shrink after the rest (row TowerRest, two stacks
        // at x +-TowerLaneX overlapping 0.6 m, a 2.37 m neck at x 0, CP1), so the last hops are the hardest. The forecourt's
        // take-off edges are open for |x -+ TowerLaneX| <= TowerTakeoffHalf, J1's landings for <= J1LandingHalf: the most off the
        // lane line that the king's reach (KingReach) allows onto row 1 (Ø3.6) and from row 7 (Ø2.8), in 0.05 m steps.
        // R927: TowerTakeoffHalf 1.0 -> 0.95 (spec v3 kept R725's 1.0): 1.0 m off the line row 1's round top lies 1.153 m from
        // the edge, past the king's 1.149 m; at 0.95 it is 1.121 m.
        public const int TowerCount = 7, TowerRest = 4;
        public const double TowerLaneX = 2.2, TowerGap = 0.85, TowerStep = 0.5, TowerFieldZ0 = ForecourtZ1, TowerFieldZ1 = J1Z0,
                            TowerTakeoffHalf = 0.95, J1LandingHalf = 0.85, TowerBottom = KillY1;
        public static readonly double[] TowerDiameters = { 3.6, 3.4, 3.2, 5.0, 3.0, 2.9, 2.8 };

        // Row k's diameter, k = 1..TowerCount.
        public static double TowerDiameter(int k) => TowerDiameters[k - 1];

        // Row k's centre, k = 1..TowerCount: each row TowerGap past the last's far edge.
        public static double TowerZ(int k)
        {
            double z = TowerFieldZ0;
            for (int j = 1; j < k; j++) z += TowerGap + TowerDiameters[j - 1];
            return z + TowerGap + TowerDiameters[k - 1] / 2;
        }

        // Row k's top at rest (its piston's middle); the forecourt is the step 0, J1 the eighth (8 x 0.5).
        public static double TowerTop(int k) => TowerStep * k;

        // Row k's far edge on the lane line (k = 0: the forecourt's edge).
        public static double TowerFarZ(int k) => k == 0 ? TowerFieldZ0 : TowerZ(k) + TowerDiameter(k) / 2;

        // The gap between rows k and k + 1 (k = 1..TowerCount - 1), d metres off the lane line: the round tops' edges there.
        public static double TowerGapOffLine(int k, double d)
        {
            double r0 = TowerDiameter(k) / 2, r1 = TowerDiameter(k + 1) / 2;
            return TowerZ(k + 1) - TowerZ(k) - Math.Sqrt(Math.Max(0, r0 * r0 - d * d)) - Math.Sqrt(Math.Max(0, r1 * r1 - d * d));
        }

        // The gap between a flat edge TowerGap off row k's edge and row k's round top, d metres off the lane line: the forecourt's
        // edge before row 1, J1's after row TowerCount.
        public static double EdgeGapOffLine(int k, double d)
        {
            double r = TowerDiameter(k) / 2;
            return TowerGap + r - Math.Sqrt(Math.Max(0, r * r - d * d));
        }

        // R927 (v5 3.1, the v4 "hydraulic coin rows"): rows TowerPistonFirst..TowerCount of both lanes ride pistons - each moving
        // stack a VaultMover (vertical travel) carrying its top part (a convex cylinder TowerPistonCapTall tall, CourseFloor, NoClimb)
        // over a piston picture - their tops TowerTop(k) + TowerPistonAmp sin(2 pi Wrap(t + phase)
        // / TowerPistonPeriod), the phase (k - TowerPistonFirst) x TowerPistonRowStep, plus TowerPistonEastShift on the east lane.
        // Rows 1..3 and the rest pair stay fixed. A hop off a piston row or onto one works while its rise at the landing - the next
        // top then, less the take-off top as the pawn left it - is at most TowerHopRise, the take-off stack's climb added to the
        // jump (a rising stack throws the pawn higher; the extra apex is taken off the rise; a falling one does not help). A hop
        // between two fixed tops is the coin hop spec v3 sized (one TowerStep, reachable at a run over 1.44 m) and always works.
        // TowerCue lights the hop onto a row, on the ring riding row k (k = TowerPistonFirst..TowerCount) or J1's edge lamp (k =
        // TowerCount + 1): Go while a run hop from the row before pressed now works and still will TowerHopWarnSeconds on, Warn
        // in that last part of the window, Stop otherwise. The J1 landing from row 7 obeys the same test.
        public const int TowerPistonFirst = 5, SideWest = -1, SideEast = 1;
        public const double TowerPistonAmp = 0.35, TowerPistonPeriod = 4.0, TowerPistonRowStep = 1.0, TowerPistonEastShift = 2.0,
                            TowerHopRise = 0.45, TowerHopWarnSeconds = 0.5, TowerPistonCapTall = 1.0;

        // Whether row k rides a piston (k 0 the forecourt .. TowerCount + 1 J1).
        public static bool TowerMoves(int k) => k >= TowerPistonFirst && k <= TowerCount;

        // Row k's piston phase on lane `side` (SideWest or SideEast).
        public static double TowerPistonPhase(int k, int side) =>
            (k - TowerPistonFirst) * TowerPistonRowStep + (side > 0 ? TowerPistonEastShift : 0);

        static double TowerAngle(int k, int side, double t) =>
            2 * Math.PI * Wrap(t + TowerPistonPhase(k, side), TowerPistonPeriod) / TowerPistonPeriod;

        // Row k's top on lane `side` at t (the forecourt, the fixed rows and J1 at rest).
        public static double TowerTop(int k, int side, double t) =>
            TowerMoves(k) ? TowerTop(k) + TowerPistonAmp * Math.Sin(TowerAngle(k, side, t)) : TowerTop(k);

        // How fast row k's top climbs at t, m/s (negative going down; at most 0.55 m/s).
        public static double TowerClimb(int k, int side, double t) =>
            TowerMoves(k) ? TowerPistonAmp * 2 * Math.PI / TowerPistonPeriod * Math.Cos(TowerAngle(k, side, t)) : 0;

        // The rise a run hop off row k (k = 0 the forecourt .. TowerCount, k + 1 = J1) on lane `side` pressed at t at speed v must
        // make, net of the take-off stack's climb: the feet fly from row k's top at t (JumpUpSpeed plus the stack's climb when it
        // rises) while the hips run on from the take-off edge at v, and come down on row k + 1's top, as it then stands, from the
        // moment the hips are TowerGap + BodyHalf on (over the next top); the rise there less the extra apex the climb gave.
        // +infinity if the feet are already under the next top as the hips reach it (the pawn hits its side).
        public static double TowerHopNeed(int k, int side, double t, double v)
        {
            double h0 = TowerTop(k, side, t), up = JumpUpSpeed + Math.Max(0, TowerClimb(k, side, t));
            double boost = up * up / (2 * RiseGravity) - JumpApex, s = (TowerGap + BodyHalf) / Math.Max(v, 1e-3);
            if (JumpFeet(s, up) < TowerTop(k + 1, side, t + s) - h0) return double.PositiveInfinity;
            double lo = s, hi = s;
            for (int n = 0; n < 200; n++)
            {
                hi = lo + 0.02;
                if (JumpFeet(hi, up) <= TowerTop(k + 1, side, t + hi) - h0) break;
                lo = hi;
            }
            for (int n = 0; n < 16; n++)
            {
                double mid = (lo + hi) / 2;
                if (JumpFeet(mid, up) <= TowerTop(k + 1, side, t + mid) - h0) hi = mid;
                else lo = mid;
            }
            return TowerTop(k + 1, side, t + hi) - h0 - boost;
        }

        // Whether a run hop off row k (onto row k + 1) on lane `side` pressed at t at speed v works.
        public static bool TowerHopOk(int k, int side, double t, double v) =>
            !TowerMoves(k) && !TowerMoves(k + 1) || TowerHopNeed(k, side, t, v) <= TowerHopRise;

        // Seconds the hop keeps working from t (0.02 s steps; 0 while it does not, a whole period if always).
        public static double TowerHopOkFor(int k, int side, double t, double v)
        {
            if (!TowerHopOk(k, side, t, v)) return 0;
            for (double s = 0.02; s < TowerPistonPeriod; s += 0.02) if (!TowerHopOk(k, side, t + s, v)) return s;
            return TowerPistonPeriod;
        }

        // The lamp of the hop onto row k (k = TowerPistonFirst..TowerCount + 1, the last J1's edge) on lane `side`, judged at a run.
        public static Cue TowerCue(int k, int side, double t)
        {
            if (!TowerHopOk(k - 1, side, t, RunSpeed)) return Cue.Stop;
            return TowerHopOk(k - 1, side, t + TowerHopWarnSeconds, RunSpeed) ? Cue.Go : Cue.Warn;
        }

        // ------------------------------------------------------------------ V14 the gold key (risky fork 1, v5 3.2)

        // A gold key hangs from a gantry beam over the coin field and swings across both lanes in the gap between rows KeyRow and
        // KeyRow + 1: the pivot (KeyPivotX, KeyPivotY, KeyPivotZ, the gap's middle), a KeyShaft shaft and at its bottom a bit
        // KeyBitWide (x) x KeyBitTall (y) x KeyBitDeep (z) whose centre hangs KeyShaft under the pivot, turned about +z by KeyAngle
        // (KeyAmplitude sin 2 pi t / KeyPeriod; positive is Unity's turn about +z, swinging the bit east): 6.6 m/s at the bottom.
        // The hit: one YardImpact shell KeyShellBeyond round the bit, along the swing (alongShare 1), KeyPush (at most KeyPush) and
        // KeyLift up, always a knockdown (KeyKnockdown), let through while overlapping - off the stack into the pit, CP1. A lamp
        // at each lane's edge on row KeyRow: Stop while the bit is within reach of the lane's line, Go while its next pass is
        // KeyGoSeconds and more away, Warn between. The bow ring, the shaft, the bit's teeth and the gantry beam are NoClimb
        // pictures and parts.
        public const int KeyRow = 5;
        public const double KeyPivotX = 0, KeyPivotY = 9.3, KeyShaft = 6.0, KeyBitWide = 1.4, KeyBitTall = 1.2, KeyBitDeep = 0.6,
                            KeyAmplitude = 40, KeyPeriod = 4.0, KeyPhase = 0, KeyShellBeyond = 0.1, KeyPush = 6, KeyLift = 1.5,
                            KeyKnockdown = 1.0, KeyGoSeconds = 0.9;

        // The pivot's z: the middle of the gap between rows KeyRow and KeyRow + 1 (40.875).
        public static double KeyPivotZ => (TowerFarZ(KeyRow) + TowerZ(KeyRow + 1) - TowerDiameter(KeyRow + 1) / 2) / 2;

        // Degrees the key is turned about +z (the bit east of the pivot for positive).
        public static double KeyAngle(double t) => KeyAmplitude * Math.Sin(2 * Math.PI * Wrap(t + KeyPhase, KeyPeriod) / KeyPeriod);

        // The bit's centre.
        public static double KeyBitX(double t) => KeyPivotX + KeyShaft * Math.Sin(KeyAngle(t) * Math.PI / 180);

        public static double KeyBitY(double t) => KeyPivotY - KeyShaft * Math.Cos(KeyAngle(t) * Math.PI / 180);

        // Half the bit's width across x, turned with the key.
        public static double KeyBitHalfX(double t)
        {
            double a = KeyAngle(t) * Math.PI / 180;
            return KeyBitWide / 2 * Math.Abs(Math.Cos(a)) + KeyBitTall / 2 * Math.Abs(Math.Sin(a));
        }

        // Whether the bit's shell reaches within BodyHalf of the line x = laneX.
        public static bool KeyAtLane(double laneX, double t) => Math.Abs(KeyBitX(t) - laneX) < KeyBitHalfX(t) + KeyShellBeyond + BodyHalf;

        // Seconds until the bit next reaches the lane's line (0.01 s steps; 0 while it is there, a whole period if never).
        public static double KeyClearFor(double laneX, double t)
        {
            if (KeyAtLane(laneX, t)) return 0;
            for (double s = 0.01; s < KeyPeriod; s += 0.01) if (KeyAtLane(laneX, t + s)) return s;
            return KeyPeriod;
        }

        // The lane lamp on row KeyRow (side SideWest or SideEast).
        public static Cue KeyCue(int side, double t)
        {
            double clear = KeyClearFor(side * TowerLaneX, t);
            return clear <= 0 ? Cue.Stop : clear >= KeyGoSeconds ? Cue.Go : Cue.Warn;
        }

        // The z band the bit's shell sweeps.
        public static double KeyBandZ0 => KeyPivotZ - KeyBitDeep / 2 - KeyShellBeyond;

        public static double KeyBandZ1 => KeyPivotZ + KeyBitDeep / 2 + KeyShellBeyond;

        // Whether a run hop off row KeyRow's far edge on lane `side` pressed at t at speed v keeps its body (BodyHalf either way of
        // the hips) out of the bit's reach: from its front meeting the band (before the take-off) to its back leaving it, every
        // 0.01 s, the bit stays off the lane.
        public static bool KeyHopClear(int side, double t, double v)
        {
            double edge = TowerFarZ(KeyRow), lane = side * TowerLaneX;
            double from = (KeyBandZ0 - BodyHalf - edge) / v, until = (KeyBandZ1 + BodyHalf - edge) / v;
            for (double s = from; s < until; s += 0.01) if (KeyAtLane(lane, t + s)) return false;
            return !KeyAtLane(lane, t + until);
        }

        // ------------------------------------------------------------------ V02' lifting gold bars (safe fork 1)

        // Three Ø BarDiameter bars across the low path (BarLength, between bearing posts in the wall and rail lines), each lifted
        // and dropped between a low pose (top 0.45: jump it) and a high pose (bottom 1.35: run under it, a standing piece being
        // HammerBodyTop tall): low hold, rise (smoothstep), high hold, fall. Bar k runs 0.7 k s ahead of bar 1 (BarPhase), so a
        // walker meets changing states, not a green wave. The hit is live only while a bar moves: a knockdown, a push straight
        // back (-z, no lift), a per-body cooldown and a let-through so a pawn floored under a falling bar is not pinned. BarLift
        // scales the travel: 0 leaves every bar static at the low pose (spec 9's knob; the functions take it as `lift`). R927 (v5
        // 3.3): the bars stand over the low path's backward belt, so a walker meets them at its ground speed, v + LowBeltSpeed: a
        // runner's 1.5 m/s is too slow to jump a low bar (BarJumpWindow shuts under 2.08 m/s) and takes them under the high pose;
        // a sprinter's 2.6 m/s still jumps them.
        // R927 (v5 C-F1): BarLetThrough 1.0 -> 2.0 s (= BarCooldown): longer than a knockdown, the get-up and the bar's low hold,
        // so a falling bar cannot catch the floored pawn under it again; the push stays -z.
        // R927 (v5 3.3): BarPhase {0, 1.2, 2.4} -> {0, 0.7, 1.4}: at a runner's 1.5 m/s on the belt the 1.2 s steps lined the bars
        // up into a green wave (86 % of the start times met all three in one state, D7's limit is 25 %); 0.7 s steps leave 9 %
        // at 1.5 m/s and 1 % at a sprinter's 2.6 m/s.
        public static readonly double[] BarZ = { 20.5, 24.0, 27.5 }, BarPhase = { 0.0, 0.7, 1.4 };
        public const double BarCycle = 3.6, BarLowHold = 1.3, BarMove = 0.5, BarHighHold = 1.3, BarDiameter = 0.4, BarLength = 6.0,
                            BarLowCentre = 0.25, BarHighCentre = 1.55, BarLift = 1, BarKnockdown = 1.0, BarPush = 2.5,
                            BarCooldown = 2.0, BarLetThrough = 2.0, BarWarnSeconds = 0.8;

        // A body overlaps a bar while its hips are within this of the bar's line.
        public const double BarPassHalf = BodyHalf + BarDiameter / 2;   // 0.5

        static double BarU(int k, double t) => Wrap(t + BarPhase[k], BarCycle);

        // 0 at the low pose .. 1 at the high pose (the travel before BarLift).
        static double BarRaise(int k, double t)
        {
            double u = BarU(k, t);
            if (u < BarLowHold) return 0;
            u -= BarLowHold;
            if (u < BarMove) return Smooth(u / BarMove);
            u -= BarMove;
            if (u < BarHighHold) return 1;
            return 1 - Smooth((u - BarHighHold) / BarMove);   // peak 1.3 x 1.5 / 0.5 = 3.9 m/s
        }

        // The bar's centre over the floor.
        public static double BarCentre(int k, double t, double lift = BarLift) =>
            BarLowCentre + lift * (BarHighCentre - BarLowCentre) * BarRaise(k, t);

        public static bool BarMoving(int k, double t, double lift = BarLift)
        {
            if (!(lift > 0)) return false;
            double u = BarU(k, t);
            return (u >= BarLowHold && u < BarLowHold + BarMove) || u >= BarLowHold + BarMove + BarHighHold;
        }

        // Seconds the bar still holds the low pose (0 while it is not there; a whole cycle if static).
        public static double BarLowFor(int k, double t, double lift = BarLift)
        {
            if (!(lift > 0)) return BarCycle;
            double u = BarU(k, t);
            return u < BarLowHold ? BarLowHold - u : 0;
        }

        // Seconds the bar still holds the high pose (0 while it is not there; never if static).
        public static double BarHighFor(int k, double t, double lift = BarLift)
        {
            if (!(lift > 0)) return 0;
            double u = BarU(k, t) - BarLowHold - BarMove;
            return u >= 0 && u < BarHighHold ? BarHighHold - u : 0;
        }

        // Seconds the bar still holds still, low or high (0 while it moves).
        public static double BarStillFor(int k, double t, double lift = BarLift) => BarLowFor(k, t, lift) + BarHighFor(k, t, lift);

        // The post lamps: Stop while it moves, Warn in a hold's last BarWarnSeconds, Go otherwise; Off on a static bar.
        public static Cue BarCue(int k, double t, double lift = BarLift)
        {
            if (!(lift > 0)) return Cue.Off;
            double still = BarStillFor(k, t, lift);
            return still <= 0 ? Cue.Stop : still <= BarWarnSeconds ? Cue.Warn : Cue.Go;
        }

        // When to press jump at speed v (over the floor), as the seconds before the hips reach a low bar's line, in [lo, hi): the
        // feet stay over its top (BarLowCentre + BarDiameter / 2) from `up` to `down` after take-off, and body and bar overlap for
        // BarPassHalf either way of the line. lo >= hi: too slow to jump it: under 2.08 m/s (the king must sprint, or run under it
        // high; on the belt a runner too). At a run [0.308, 0.389), 0.08 s wide; at a sprint [0.247, 0.450).
        public static void BarJumpWindow(double v, out double lo, out double hi)
        {
            double top = BarLowCentre + BarDiameter / 2, apex = JumpApex;
            double up = (JumpUpSpeed - Math.Sqrt(JumpUpSpeed * JumpUpSpeed - 2 * RiseGravity * top)) / RiseGravity,
                   down = JumpUpSpeed / RiseGravity + Math.Sqrt(2 * (apex - top) / FallGravity);
            double half = BarPassHalf / Math.Max(v, 1e-3);
            lo = up + half;
            hi = down - half;
        }

        // A walker's speed over the floor at z on the low path at v (the belt's carry under it there).
        public static double LowPathGroundSpeed(double z, double v) => z >= LowBeltZ0 && z < LowBeltZ1 ? v + LowBeltSpeed : v;

        // ------------------------------------------------------------------ V03' vault-door leaves (safe fork 1)

        // Two doors across the low path, each two leaves BulkheadLeafLength long: the west leaf hinged at the hall wall (x
        // LowPathX0), the east one at the rail (x LowPathX1), both on the door's hinge line BulkheadZ, parked open along +z (z
        // BulkheadZ..+BulkheadLeafLength) against the wall or rail. A leaf swings shut over its own half at BulkheadLeafAngle =
        // 90 x BulkheadOut on R725's bulkhead timing: the leaves of a door half a cycle apart (one closes as the other opens),
        // door 2 half a cycle from door 1. While no leaf moves one half is wide open (its leaf parked) and the other shut; through
        // each swap the opening slides across the middle and narrows to 1.76 m (both leaves at 45 deg), so a body always fits.
        // (Spec v3's "one 3 m half is always open" holds outside the swaps only: a leaf is away from its parking 4.6 s of every
        // 6, so no phasing keeps one of the two parked throughout.) A shove only (no knockdown), push <= BulkheadPush; the
        // reopening stroke must push a pawn along +z, out of the parking zone, never pin it against the wall or rail (the
        // component's job).
        // R927: BulkheadLeg 1.3 -> 1.6 (rest 1.7 -> 1.4): on a 3 m leaf the R725 leg swung the tip at 4.71 m/s at its peak, past
        // the 3.9 m/s limit; 1.6 s with the same 0.3 s ramps keeps it at 3.62 m/s.
        public static readonly double[] BulkheadZ = { 31.0, 35.5 }, BulkheadPhase = { 0.0, 3.0 };
        public const double BulkheadCycle = 6.0, BulkheadLeg = 1.6, BulkheadRamp = 0.3, BulkheadWarnSeconds = 1.0;
        public const double BulkheadHalfWidth = (LowPathX1 - LowPathX0) / 2, BulkheadLeafLength = 3.0, BulkheadLeafTall = 3.4,
                            BulkheadLeafThick = 0.4, BulkheadPush = 2.5;
        public static double BulkheadRest => BulkheadCycle / 2 - BulkheadLeg;   // 1.4 s parked, 1.4 s shut

        static double BU(int b, int side, double t) => Wrap(t + BulkheadPhase[b] + (side > 0 ? BulkheadCycle / 2 : 0), BulkheadCycle);

        // 0 parked .. 1 shut across its half; side -1 the west leaf, +1 the east one.
        public static double BulkheadOut(int b, int side, double t)
        {
            double u = BU(b, side, t), r = BulkheadRest;
            if (u < r) return 0;
            u -= r;
            if (u < BulkheadLeg) return SortingYardRules.Profile(u, BulkheadLeg, BulkheadRamp);
            u -= BulkheadLeg;
            if (u < r) return 1;
            u -= r;
            return 1 - SortingYardRules.Profile(u, BulkheadLeg, BulkheadRamp);
        }

        // Degrees from parked along +z (0) to shut across the low path (90).
        public static double BulkheadLeafAngle(int b, int side, double t) => 90 * BulkheadOut(b, side, t);

        // How far across from its hinge line the leaf reaches.
        public static double BulkheadLeafReach(int b, int side, double t) =>
            BulkheadLeafLength * Math.Sin(BulkheadLeafAngle(b, side, t) * Math.PI / 180);

        // Whether a body at x (across from the low path's middle, -3..3) meets a leaf: the leaf of either side reaches across
        // past the body's near edge (spec v3's rule: wherever along the leaf's sweep the body is, and the leaf's thickness, which
        // narrows a half by 0.4 m beside its parked leaf, not counted).
        public static bool BulkheadBlocked(int b, double x, double t) =>
            BulkheadLeafReach(b, -1, t) > x + BulkheadHalfWidth - BodyHalf || BulkheadLeafReach(b, 1, t) > BulkheadHalfWidth - x - BodyHalf;

        // Seconds a body at x stays clear (0.02 s steps): 0 while blocked, a whole cycle if never.
        public static double BulkheadClearFor(int b, double x, double t)
        {
            if (BulkheadBlocked(b, x, t)) return 0;
            for (double s = 0.02; s < BulkheadCycle; s += 0.02) if (BulkheadBlocked(b, x, t + s)) return s;
            return BulkheadCycle;
        }

        // The floor strip of one half, judged at the half's middle.
        public static Cue BulkheadCue(int b, int side, double t)
        {
            double c = BulkheadClearFor(b, side * BulkheadHalfWidth / 2, t);
            return c >= BulkheadWarnSeconds ? Cue.Go : c > 0 ? Cue.Warn : Cue.Stop;
        }

        // ------------------------------------------------------------------ V04 dial hammers (risky fork 2)

        // Two Spinners turning about +x over the walkway, axles HammerAxleAbove over it at HammerAxleX, in the same phase (D4: the
        // art's pair; R725's half-turn pair let sprinters chain 94 %): nobody chains both in one clear window (it takes 4.7 m/s),
        // everyone stops once in the rest cell between their zones. Angle 0 is the head hanging down; positive turns sweep -z at
        // the bottom. R927 (v5 3.4, the v4 "hammer knock-off"): the hit throws the pawn off the walkway rather than back along it:
        // each hammer's one shell pushes mostly sideways, away from the head's middle line (x = HammerAxleX) - HammerAlongShare
        // along the sweep, the knockback HammerSidePush (at most HammerSidePush), HammerLift up, always a knockdown
        // (HammerKnockdown) - and the walkway has no rails, so a hit ends in the pit and respawns at CP2. The rest cell between the
        // zones stays untouched. The floor patches (B-G1) cover each zone: x WalkX0 + 0.3..WalkX1 - 0.3, z axle -+ HammerZoneHalf.
        public static readonly double[] HammerAxleZ = { 65.5, 77.5 };
        public const double HammerAxleX = (WalkX0 + WalkX1) / 2, HammerDegreesPerSecond = 60, HammerPairSeconds = 0, HammerAxleAbove = 4.4,
                            HammerInner = 2.9, HammerOuter = 4.3, HammerAlong = 2.2, HammerAcross = 6.4, HammerBodyTop = 1.2,
                            HammerBodyMargin = 0.4, HammerKnockdown = 1.0, HammerSidePush = 5.5, HammerAlongShare = 0.25, HammerLift = 1.0;

        public static double HammerPhase(int i) => i * HammerPairSeconds;   // the same phase

        public static double HammerAngle(int i, double t) => Wrap(HammerDegreesPerSecond * (t + HammerPhase(i)), 360);

        // The head's outer corner, from the axle.
        static double Corner => Math.Sqrt(HammerOuter * HammerOuter + HammerAlong * HammerAlong / 4);

        // Half the arc (degrees either side of hanging down) through which part of the head is below HammerBodyTop.
        public static double HammerBodyHalfAngle =>
            (Math.Acos((HammerAxleAbove - HammerBodyTop) / Corner) + Math.Atan2(HammerAlong / 2, HammerOuter)) * 180 / Math.PI;   // 58.22

        // Half the length of walkway the head sweeps at body height, plus a margin.
        public static double HammerZoneHalf => Math.Sqrt(Corner * Corner - Math.Pow(HammerAxleAbove - HammerBodyTop, 2)) + HammerBodyMargin;   // 3.48

        public static bool HammerAtBody(int i, double t)
        {
            double a = HammerAngle(i, t), b = HammerBodyHalfAngle;
            return a <= b || a >= 360 - b;
        }

        // Seconds until the head is down at body height again (0 while it is there).
        public static double HammerClearFor(int i, double t)
        {
            double a = HammerAngle(i, t), b = HammerBodyHalfAngle;
            return a <= b || a >= 360 - b ? 0 : (360 - b - a) / HammerDegreesPerSecond;
        }

        // Seconds since the head left body height (0 while it is there).
        public static double HammerSinceClear(int i, double t)
        {
            double a = HammerAngle(i, t), b = HammerBodyHalfAngle;
            return a <= b || a >= 360 - b ? 0 : (a - b) / HammerDegreesPerSecond;
        }

        // The z of the head's middle.
        public static double HammerHeadZ(int i, double t) => HammerAxleZ[i] - (HammerInner + HammerOuter) / 2 * Math.Sin(HammerAngle(i, t) * Math.PI / 180);

        // Stop at body height, Warn in the last second before it, Go for a second after it leaves, Off otherwise.
        public static Cue HammerCue(int i, double t) =>
            HammerAtBody(i, t) ? Cue.Stop : HammerClearFor(i, t) < 1 ? Cue.Warn : HammerSinceClear(i, t) < 1 ? Cue.Go : Cue.Off;

        // ------------------------------------------------------------------ V05 crown press (safe fork 2)

        // A die as wide as the court (D5: a round die on a round dais could be walked round), drawn as the crown chest on four
        // chains. The cycle starts at a landing: sit, rise (smoothstep), up, warning, fall. The die's one crush shell (the
        // builder's YardImpact round it) reaches PressCrushBeyond past its faces and ends and PressCrushBelow under its bottom,
        // so a standing piece (its top HammerBodyTop over the floor, as the hammers judge it) is clear of that reach only while
        // the die's bottom stands PressHeadroom over the floor. VaultPressWave is R725's.
        public const double PressX = (CourtX0 + CourtX1) / 2, PressZ = 59, PressDieAcross = CourtX1 - CourtX0, PressDieAlong = 4.0, PressDieTall = 1.6, PressDrop = 3.8,
                            PressPeriod = 5.0, PressSit = 0.4, PressRise = 1.0, PressWarnSeconds = 1.2, PressFall = 0.25,
                            PressBandOut = 1.8, PressWaveSeconds = 0.3, PressWavePush = 4.0, PressWaveLift = 2.0,
                            PressKnockdown = 1.0, PressCrushPush = 6.0, PressCrushBeyond = 0.15, PressCrushBelow = 0.3;
        public const double PressHeadroom = HammerBodyTop + PressCrushBelow;   // 1.5
        public static double PressBandZ0 => PressZ - PressDieAlong / 2 - PressBandOut;   // 55.2
        public static double PressBandZ1 => PressZ + PressDieAlong / 2 + PressBandOut;   // 62.8

        public enum PressStage { Down, Rising, Up, Warning, Falling }

        public static double PressSinceLanding(double t) => Wrap(t, PressPeriod);

        public static double PressLandsIn(double t) => PressPeriod - PressSinceLanding(t);

        public static PressStage PressAt(double t)
        {
            double s = PressSinceLanding(t);
            if (s < PressSit) return PressStage.Down;
            if (s < PressSit + PressRise) return PressStage.Rising;
            if (s < PressPeriod - PressFall - PressWarnSeconds) return PressStage.Up;   // 2.15 s up
            return s < PressPeriod - PressFall ? PressStage.Warning : PressStage.Falling;
        }

        // 1 on the floor .. 0 up.
        public static double PressLowered(double t)
        {
            double s = PressSinceLanding(t);
            if (s < PressSit) return 1;
            if (s < PressSit + PressRise) return 1 - Smooth((s - PressSit) / PressRise);
            double f = s - (PressPeriod - PressFall);
            if (f < 0) return 0;
            double u = f / PressFall;
            return u * u;   // lands at 2 x 3.8 / 0.25 = 30.4 m/s
        }

        // The die's bottom over the court's floor.
        public static double PressDieBottom(double t) => PressDrop * (1 - PressLowered(t));

        // Whether a body may step into the band now and cross it at the steady speed that takes crossSeconds over the band's
        // length: a body BodyHalf either way of its middle along z, its front on the band's south edge now (its middle on the
        // wait line, PressBandZ0 - BodyHalf). Not in the landing's wave; its middle (the wave judges the hips) out of the band
        // 0.1 s before the next landing; and no part of it within the crush shell's reach while the die's bottom is under
        // PressHeadroom - checked from its front's way in to its back's way out, at both ends and every 0.05 s between.
        // R725: it used to put the middle on the band's edge and keep only the middle from under the die, so a sprinter let go
        // at 0.33 s met the die with its front while the bottom was 1.05 m up (the shell 0.3 m under that), and a runner let go
        // at 0.30 s had its hips on the band's edge as the wave reached it.
        public static bool PressSafeToCross(double t, double crossSeconds)
        {
            if (!(crossSeconds > 0)) return false;
            double v = (PressBandZ1 - PressBandZ0) / crossSeconds, middle = PressBandZ0 - BodyHalf;
            if (PressSinceLanding(t) < PressWaveSeconds || PressLandsIn(t) <= (PressBandZ1 - middle) / v + 0.1) return false;
            double reach = PressDieAlong / 2 + PressCrushBeyond + BodyHalf;
            double enter = (PressZ - reach - middle) / v, leave = (PressZ + reach - middle) / v;
            for (double tau = enter; tau < leave; tau += 0.05) if (PressDieBottom(t + tau) < PressHeadroom) return false;
            return PressDieBottom(t + leave) >= PressHeadroom;
        }

        // Stop during the landing's wave; Go while a runner may step in (PressSafeToCross at RunSpeed); Warn from "too late to
        // step in" through the fall.
        public static Cue PressCue(double t) => PressSinceLanding(t) < PressWaveSeconds ? Cue.Stop
            : PressSafeToCross(t, (PressBandZ1 - PressBandZ0) / RunSpeed) ? Cue.Go : Cue.Warn;

        // ------------------------------------------------------------------ V06' backward belts (safe fork 2; the low path, v5 3.3)

        // Belt 0 is the bridge, carrying riders back toward J1 (-x) at BridgeBeltSpeed, its speed counted along +x; belt 1 is the
        // strip's emerald belt between the leaves, carrying them back (-z) at StripBeltSpeed, counted along +z; belt 2 (R927, v5
        // 3.3, the v4 "low-path conveyor") the low path's first stretch (x LowPathX0..LowPathX1, z LowBeltZ0..LowBeltZ1) under the
        // lifting bars, back (-z) at LowBeltSpeed, counted along +z, its slats inked. All always run, constantly, and never faster
        // than 1.5 m/s (R518). VaultBeltSurface and VaultSlats turn to run along their belt.
        public const int BeltBridge = 0, BeltStrip = 1, BeltLow = 2, BeltCount = 3;
        public const double BridgeBeltSpeed = -1.0, StripBeltSpeed = -1.2, LowBeltSpeed = -1.0;

        // m/s along the belt's own axis (+x for the bridge, +z for the strip and the low path).
        public static double BeltSpeed(int belt, double t) => belt == BeltBridge ? BridgeBeltSpeed : belt == BeltStrip ? StripBeltSpeed : LowBeltSpeed;

        // The belt's length along its axis.
        public static double BeltLength(int belt) =>
            belt == BeltBridge ? BridgeX1 - BridgeX0 : belt == BeltStrip ? StripZ1 - StripZ0 : LowBeltZ1 - LowBeltZ0;

        // All always run back: red.
        public static Cue BeltCue(int belt, double t) => Cue.Stop;

        // Metres a point of the belt has moved along its axis since clock 0 (closed form; the slats use it).
        public static double BeltTravel(int belt, double t) => BeltSpeed(belt, t) * t;

        // Seconds to ride `length` metres of a belt walking at v from t (0.02 s steps, at most 60): the bots' belt timing and the
        // fork models. Arrival allows 1e-9 m, so rounding alone never decides the last step (R725 Core test "Royal vault clock").
        public static double BeltRideSeconds(int belt, double t, double v, double length)
        {
            double z = 0, s = 0;
            while (z < length - 1e-9 && s < 60)
            {
                z += (v + BeltSpeed(belt, t + s)) * 0.02;
                s += 0.02;
            }
            return s;
        }

        // ------------------------------------------------------------------ V08 roof drawers (risky fork 2)

        // Three drawers sweep the ledge's full width out of the roof cabinet: the face is at ShelfX1 when in, at ShelfX0 (the
        // ledge's open west edge, over the pit) when out. The wave runs toward the walker (DrawerPhase: drawer k's events 1.6 k s
        // earlier; R725's -1.5 s was a green wave): nobody passes all three without stopping in a cell between them. A sweep goes
        // off the open edge (ShelfOpenZ0..ShelfOpenZ1) into the pit and respawns at CP3 (c4: CP4 stands on V2, past the hop), so
        // the pawn climbs the face again.
        public static readonly double[] DrawerZ = { 92.9, 97.1, 101.3 }, DrawerPhase = { 0.0, 1.6, 3.2 };
        public const double ShelfX0 = V1X0, ShelfX1 = CabinetX0, ShelfZ0 = ApronZ1, ShelfOpenZ0 = ApronZ1, ShelfOpenZ1 = V1Z1;
        public const double ShelfX = (ShelfX0 + ShelfX1) / 2;   // -3, the ledge's middle line
        public const double DrawerLong = 2.4, DrawerTravel = ShelfX1 - ShelfX0, DrawerRest = 2.4, DrawerOutSeconds = 1.0, DrawerHold = 0.4,
                            DrawerInSeconds = 1.0, DrawerRamp = 0.25, DrawerWarnSeconds = 1.0;
        public static double DrawerCycle => DrawerRest + DrawerOutSeconds + DrawerHold + DrawerInSeconds;   // 4.8

        // R725 fun pass: how long a drawer's knockdown keeps the pawn down (the builder's YardImpact knockdownSeconds, a face
        // coming at over 3 m/s). R725 swept pawns onto its belts; here the sweep throws them off the ledge into the pit.
        public const double DrawerKnockdown = 1.8;

        // R725 review: the drawer's hit (the builder's YardImpact shell round the drawer) starts DrawerShellBeyond west of the
        // face, as the press's crush shell reaches PressCrushBeyond past the die, so DrawerClearFor and the fork 2 model time a
        // body against that reach (DrawerReachX), not the face.
        public const double DrawerShellBeyond = 0.3;

        static double DU(int i, double t) => Wrap(t + DrawerPhase[i], DrawerCycle);

        // 0 in the cabinet .. 1 out across the ledge.
        public static double DrawerOut(int i, double t)
        {
            double u = DU(i, t);
            if (u < DrawerRest) return 0;
            u -= DrawerRest;
            if (u < DrawerOutSeconds) return SortingYardRules.Profile(u, DrawerOutSeconds, DrawerRamp);
            u -= DrawerOutSeconds;
            if (u < DrawerHold) return 1;
            u -= DrawerHold;
            return 1 - SortingYardRules.Profile(u, DrawerInSeconds, DrawerRamp);   // face peak 4 / 0.75 = 5.33 m/s
        }

        public static double DrawerFaceX(int i, double t) => ShelfX1 - DrawerTravel * DrawerOut(i, t);

        // How far west the drawer's hit reaches: its shell's west face.
        public static double DrawerReachX(int i, double t) => DrawerFaceX(i, t) - DrawerShellBeyond;

        // The last DrawerWarnSeconds of the rest.
        public static bool DrawerWarn(int i, double t)
        {
            double u = DU(i, t);
            return u >= DrawerRest - DrawerWarnSeconds && u < DrawerRest;
        }

        // Seconds the drawer's reach (DrawerReachX) stays east of a body at x (0.02 s steps): 0 while it is not, a whole cycle
        // if always.
        public static double DrawerClearFor(int i, double x, double t)
        {
            if (DrawerReachX(i, t) < x + BodyHalf) return 0;
            for (double s = 0.02; s < DrawerCycle; s += 0.02) if (DrawerReachX(i, t + s) < x + BodyHalf) return s;
            return DrawerCycle;
        }

        // Warn in the last second of the rest, Stop while out or moving, Off in the cabinet.
        public static Cue DrawerCue(int i, double t) => DrawerWarn(i, t) ? Cue.Warn : DrawerOut(i, t) > 0 ? Cue.Stop : Cue.Off;

        // ------------------------------------------------------------------ V09' tipping leaves (safe fork 2)

        // PlateCount leaves a side along the strip (D6): row 0 west (x StripX0..StripBeltX0), row 1 east (StripBeltX1..StripX1),
        // each hinged at the belt's edge (PlateHingeX) so its rail-side edge lifts, as drawn: a rider slides onto the belt, and a
        // raised leaf leaves a hole to the pit between its edge and the rail (a fall respawns at CP6). The rows run half a cycle
        // apart: one is always flat, and both are flat for 1.2 s twice a cycle. Raised leaves are NoClimb (VaultPlate).
        public const int PlateCount = 2;
        public const double PlateZ0 = StripZ0, PlatePitch = 12, PlateWide = 2.97, PlateLong = 11.97, PlateCycle = 8.0, PlateRaise = 1.0,
                            PlateHold = 0.8, PlateLower = 1.0, PlateAngleMax = 60, PlateWarnSeconds = 1.6, PlateSlipAngle = 12;
        public static readonly double[] PlateHingeX = { StripBeltX0, StripBeltX1 };
        public static double PlateFlat => PlateCycle - PlateRaise - PlateHold - PlateLower;   // 5.2

        public static double PlatePhase(int row) => row * PlateCycle / 2;   // 0, 4

        static double PU(int row, double t) => Wrap(t + PlatePhase(row), PlateCycle);

        // Degrees the rail-side edge is lifted.
        public static double PlateAngle(int row, double t)
        {
            double u = PU(row, t);
            if (u < PlateFlat) return 0;
            u -= PlateFlat;
            if (u < PlateRaise) return PlateAngleMax * Smooth(u / PlateRaise);
            u -= PlateRaise;
            if (u < PlateHold) return PlateAngleMax;
            u -= PlateHold;
            return PlateAngleMax * (1 - Smooth(u / PlateLower));   // peak 90 deg/s: the rail-side edge 4.67 m/s
        }

        // Seconds the row still lies flat (0 while it is tilted).
        public static double PlateFlatFor(int row, double t)
        {
            double u = PU(row, t);
            return u < PlateFlat ? PlateFlat - u : 0;
        }

        // The PlateWarnSeconds warning, and the lift after it.
        public static bool PlateWarn(int row, double t) => PU(row, t) >= PlateFlat - PlateWarnSeconds;

        // Stop while tilted, Warn during the warning, Off otherwise.
        public static Cue PlateCue(int row, double t) => PlateAngle(row, t) > 0 ? Cue.Stop : PlateWarn(row, t) ? Cue.Warn : Cue.Off;

        // ------------------------------------------------------------------ V13 the climb face (risky fork 2)

        // The vault's one climbable face (D2, D3): V1's south face over the landing, x FaceX0..FaceX1, y FaceFoot..FaceTop, made
        // of `Climb ...` parts - a low and a high ClimbPlate-thick plate in front of V1's NoClimb body (front ClimbFaceFrontZ) and
        // between them, in the band ClimbBandLow..ClimbBandHigh, a chest of drawers: ClimbFiles files ClimbFileWide wide, each
        // with one drawer front flush with the plates when in, ClimbDrawerTravel out when out, riding its own VaultMover root
        // with a NoClimb body ClimbDrawerBodyDeep deep behind it (no floor on it, too shallow to top out on). A drawer rests,
        // punches out, holds and goes back in; the files run 1.6 s apart, so at most one is out at a time. The hit (a YardImpact
        // reaching ClimbPunchReach in front of the front) is live only while punching out: it pushes ClimbPunchPush toward -z
        // and ClimbPunchLift up, no knockdown, and a climber always lets go and drops at most 2.5 m onto the landing. The file
        // lamps (at ClimbLampY, facing -z): Stop while the drawer is out or moving, Warn in the rest's last ClimbWarnSeconds, Go
        // while the next punch is ClimbGoSeconds and more away, Off between.
        // R927 (v5 C-F2): ClimbGoSeconds 2.2 -> 2.4: a pawn latching on green crosses the band (2.08 s) 0.32 s before the punch,
        // not 0.12 s; a rook's crossing (2.98 s) outlasts most of the green, so the sign tells rooks to latch as a drawer has
        // just gone back in ("룩은 서랍이 막 들어갔을 때").
        public const double FaceZ = V1Z0, FaceX0 = WalkX0, FaceX1 = WalkX1, FaceFoot = Gallery, FaceTop = Roof, ClimbPlate = 0.2;
        public const double ClimbFaceFrontZ = FaceZ - ClimbPlate;   // 86.8
        public const int ClimbFiles = 3;
        public const double ClimbFileWide = 2.0, ClimbBandLow = 5.5, ClimbBandHigh = 6.5, ClimbDrawerTravel = 0.35, ClimbDrawerBodyDeep = 0.6,
                            ClimbRest = 3.3, ClimbOut = 0.3, ClimbHold = 0.6, ClimbIn = 0.6, ClimbPunchPush = 2.5, ClimbPunchLift = 0.5,
                            ClimbPunchReach = 0.25, ClimbWarnSeconds = 1.0, ClimbGoSeconds = 2.4, ClimbLampY = 8.1;
        public static readonly double[] ClimbPhase = { 0.0, 1.6, 3.2 };
        // 4.8, summed so that it is the double 4.8 exactly (left to right it is 4.799999999999999, and the files drift off the
        // clock test's whole periods at Unix-scale times).
        public static double ClimbCycle => ClimbRest + (ClimbOut + ClimbHold + ClimbIn);
        // Where a climber's hips stand at the face's foot (P13), and the height of the fixed band the face's span probes (the
        // low plate's middle).
        public const double ClimbStandZ = 86.6, ClimbProbeY = (FaceFoot + ClimbBandLow) / 2;   // 4.75

        // File k's middle, and the file a climber at x is in (-1 off the face).
        public static double ClimbFileX(int k) => FaceX0 + ClimbFileWide * (k + 0.5);

        public static int ClimbFileAt(double x) => x < FaceX0 || x > FaceX1 ? -1 : Math.Min(ClimbFiles - 1, (int)Math.Floor((x - FaceX0) / ClimbFileWide));

        static double CU(int k, double t) => Wrap(t + ClimbPhase[k], ClimbCycle);

        // 0 in .. 1 out (smoothstep strokes).
        public static double ClimbDrawerOut(int k, double t)
        {
            double u = CU(k, t);
            if (u < ClimbRest) return 0;
            u -= ClimbRest;
            if (u < ClimbOut) return Smooth(u / ClimbOut);   // peak 0.35 x 1.5 / 0.3 = 1.75 m/s
            u -= ClimbOut;
            if (u < ClimbHold) return 1;
            return 1 - Smooth((u - ClimbHold) / ClimbIn);
        }

        // The z of the drawer front's outer (-z) face: ClimbFaceFrontZ in, ClimbDrawerTravel nearer the landing out.
        public static double ClimbDrawerFrontZ(int k, double t) => ClimbFaceFrontZ - ClimbDrawerTravel * ClimbDrawerOut(k, t);

        // Whether the drawer is punching out (the only time its hit is live).
        public static bool ClimbPunching(int k, double t)
        {
            double u = CU(k, t);
            return u >= ClimbRest && u < ClimbRest + ClimbOut;
        }

        // Seconds until the drawer next starts punching out (0 while it punches).
        public static double ClimbPunchIn(int k, double t)
        {
            double u = CU(k, t);
            if (u < ClimbRest) return ClimbRest - u;
            return u < ClimbRest + ClimbOut ? 0 : ClimbCycle - u + ClimbRest;
        }

        // The file's lamp: Stop out or moving, Warn in the rest's last ClimbWarnSeconds, Go while the punch is ClimbGoSeconds
        // and more away, Off between.
        public static Cue ClimbFileCue(int k, double t)
        {
            double u = CU(k, t);
            if (u >= ClimbRest) return Cue.Stop;
            double punch = ClimbRest - u;
            return punch <= ClimbWarnSeconds ? Cue.Warn : punch >= ClimbGoSeconds ? Cue.Go : Cue.Off;
        }

        // The pawn's climb (RagdollTuning: climbSpeed 1.2 m/s, climbTopOut 0.45 s, climbStaminaMax 8 s drained at 1 a second
        // while climbing, nothing in the top-out), times a piece's Climb (ChessPieces: the rook's 0.7). A climber is modelled as
        // a ClimbBodyTall body whose bottom starts at the face's foot as it latches.
        public const double ClimbUpSpeed = 1.2, ClimbTopOut = 0.45, StaminaSeconds = 8, ClimbBodyTall = 1.0;

        // Seconds from latching at the foot to standing on top of h metres of face: a pawn 4 m in 3.33 + 0.45 = 3.78 s, a rook
        // 4.76 + 0.45 s.
        public static double ClimbSeconds(double h, double scale) => h / (ClimbUpSpeed * scale) + ClimbTopOut;

        // The share of a full stamina bar that h metres of climbing spend: a pawn 4 m 42 %, a rook 60 %.
        public static double ClimbStaminaShare(double h, double scale) => h / (ClimbUpSpeed * scale) / StaminaSeconds;

        // Seconds after latching at the foot that the climber's body enters the band and leaves it: a pawn 0.42 and 2.08 s.
        public static double ClimbBandEnters(double scale) => Math.Max(0, ClimbBandLow - FaceFoot - ClimbBodyTall) / (ClimbUpSpeed * scale);

        public static double ClimbBandLeaves(double scale) => (ClimbBandHigh - FaceFoot) / (ClimbUpSpeed * scale);

        // Whether a climber latching on file k now passes the band while that drawer stays in (a rest from before it enters
        // the band until after it leaves).
        public static bool ClimbSafeToLatch(int k, double t, double scale)
        {
            double enter = ClimbBandEnters(scale), leave = ClimbBandLeaves(scale);
            return CU(k, t + enter) + (leave - enter) <= ClimbRest;
        }

        // ------------------------------------------------------------------ V15 rolls (safe fork 2's gallery, v5 3.5; the ramp, v5 4.5)

        // Two RollingSpawners - the grand stair's random rolls, RollingSchedule's three rules keeping a lane free to step aside
        // into - configured from these (RollingSpawner's code-side Configure). Big rolls are gold coins on edge (RollBigDiameter
        // round, RollBigThick across the lane: step aside), small ones gold bar logs (RollSmallDiameter round, RollSmallLength
        // across the lane: jump them), rolling RollSpeed down the way (-z) out of holes that glow RollWarning before. A big one
        // knocks down (RollBigKnockdown) and pushes back down the way, a small one staggers (RollSmallPush, RollSmallLift). Every
        // PC draws a roll alike from the section's seed and the spawner's salt; only the authority hits.
        //   gallery  the east gallery (x Stair2X0..Stair2X1 at Terrace, Stair2Z1..GalleryZ1): GalleryRollLaneX, out of holes at
        //            GalleryRollHoleZ into a grate at GalleryRollDrainZ in front of stair 2's top (a roll is gone by the stair's
        //            top edge: nothing rolls down the stair), flat; railed, so nobody falls. A big one pushes GalleryRollBigPush
        //            back and GalleryRollBigLift up.
        //   ramp     the coin chute ramp: RampRollLaneX, its three thirds, out of holes at RampRollHoleZ by its top into a grate at
        //            RampRollDrainZ by its foot, along the ramp's own slope (RampRollProfile*). A big one pushes RampRollBigPush back
        //            down the ramp and RampRollBigLift up.
        // R927 (v5 4.5): the ramp's profile is the ramp's own line, (RampZ1, Mint) to (RampZ0, Terrace); the spec's corners (155.6,
        // 8) and (144.4, 6) floated a roll 0.07 m over the ramp by the holes and sank it 0.07 m into it by the grate.
        // A coin is a disc to RollingSpawner (a roll shorter across than it is round): its body a drum and its strike reaching
        // RollStrikeReach past its rim and its two faces - so a body RollBigThick / 2 + RollStrikeReach off the coin's mid-plane,
        // its middle CoinDodge off the lane's line, is passed, inside its own 2.6 m lane (step aside). A bar is a log: struck
        // RollStrikeReach round it over RollSmallLength, all but 0.1 m of its lane (jump it on the gallery's flat; up the ramp a
        // hop cannot clear one - the slope rises under it - so there change lanes, as the ramp's sign says).
        public const double RollStrikeReach = 0.12;
        public static double CoinDodge => RollBigThick / 2 + RollStrikeReach + BodyHalf;
        public const double RollSpeed = 4.5, RollWarning = 0.8, RollLaneWide = 2.6, RollBigDiameter = 1.6, RollBigThick = 0.4,
                            RollSmallDiameter = 0.5, RollSmallLength = 2.4, RollBigKnockdown = 1.0, RollSmallPush = 3, RollSmallLift = 1;
        public static readonly double[] GalleryRollLaneX = { 21.2, 24.2 };
        public const double GalleryRollHoleZ = 112.0, GalleryRollDrainZ = 102.0, GalleryRollMinGap = 1.6, GalleryRollMaxGap = 2.4,
                            GalleryRollBigPush = 5, GalleryRollBigLift = 1;
        public static readonly double[] GalleryRollProfileZ = { GalleryZ1, Stair2Z1 }, GalleryRollProfileY = { Terrace, Terrace };
        public static readonly double[] RampRollLaneX =
            { RampX0 + (RampX1 - RampX0) / 6, (RampX0 + RampX1) / 2, RampX1 - (RampX1 - RampX0) / 6 };
        // R927 (the first bot probe, 11-29): a coin pushes RampRollBigPush 4 and lifts RampRollBigLift 1, not the spec's 6 and 2 -
        // with those a knocked-down pawn slid 6.5-7.5 m back down the slope, one to the ramp's foot at 10 m/s (a fling).
        public const double RampRollHoleZ = 155.6, RampRollDrainZ = 144.4, RampRollMinGap = 1.4, RampRollMaxGap = 2.2,
                            RampRollBigPush = 4, RampRollBigLift = 1;
        public static readonly double[] RampRollProfileZ = { RampZ1, RampZ0 }, RampRollProfileY = { Mint, Terrace };
        public const int GalleryRollSalt = 1, RampRollSalt = 2;

        // The rules a spawner hands RollingSchedule (RollingSpawner.OnSection: its lanes and gaps, the rest the defaults).
        public static RollingSchedule.Rules GalleryRollRules() =>
            new RollingSchedule.Rules { Lanes = GalleryRollLaneX.Length, MinGap = GalleryRollMinGap, MaxGap = GalleryRollMaxGap };

        public static RollingSchedule.Rules RampRollRules() =>
            new RollingSchedule.Rules { Lanes = RampRollLaneX.Length, MinGap = RampRollMinGap, MaxGap = RampRollMaxGap };

        // The height of a spawner's riding surface at z, its corners (zs[i], ys[i]) from the top down: RollingSpawner.Profile's
        // rule (linear between the corners, flat beyond).
        public static double RollProfile(double[] zs, double[] ys, double z)
        {
            if (zs.Length == 0) return 0;
            if (z >= zs[0]) return ys[0];
            for (int i = 1; i < zs.Length; i++)
                if (z >= zs[i])
                {
                    double f = zs[i - 1] == zs[i] ? 0 : (z - zs[i]) / (zs[i - 1] - zs[i]);
                    return ys[i] + (ys[i - 1] - ys[i]) * f;
                }
            return ys[ys.Length - 1];
        }

        // ------------------------------------------------------------------ V16 tipping chandeliers (risky fork 3, v5 4.2)

        // Three round decks hang over the chasm on the line x ChandelierX (ChandelierDiameter, ChandelierThick, top ChandelierTop:
        // level with the terrace and the mint landing), ChandelierGap apart edge to edge on the line from the launch lip to the
        // landing. Each tips about the z axis toward -x (west: positive is Unity's turn about +z, the west edge going down) on a
        // ChandelierCycle: level, tilt (smoothstep) to ChandelierAngleMax, hold, back. Chandelier k's events come ChandelierPhase[k]
        // earlier - R927 (the first full bot runs, 11-29): k x 0.6 s LATER, a wave that runs on ahead of the walker (decks 1, 2, 3
        // tip in turn). The spec's k x 0.9 s sooner (a wave toward the walker) left no way over but chaining all three inside
        // Level - 2 x 0.9 = 2.9 s, which no pace makes (3.2-3.9 s), and no wait on a deck (the deck under the walker tips 0.9 s
        // after the one ahead, which stays tipped 1.3 s): careful walkers chained from 1-4 % of the start times. Now a careful one
        // sets off as deck 1 levels and follows the wave (it chains from about a quarter to a half of the start times), while one
        // who goes at any time is thrown about half the time (48-69 % on the model). Steeper than
        // ChandelierSlipAngle the deck is wet and pulls its riders downhill (ChandelierSlideAssist m/s^2, up to ChandelierSlideLimit
        // m/s down its slope): off its west edge into the pit, CP7. R927 (the first bot probe, 11-29): at VaultPlate's 6 m/s^2 and
        // 4 m/s a blind runner on a tipping deck ran off its far edge before it slid off the west one - 12.5 % of blind crossings
        // fell (spec v5 7 wants 40 % and more); twice that pull throws a rider caught on it off within about half a second, and
        // changes no timing a careful walker reads. The rim riding each deck: Stop while tipped, Warn in the last
        // ChandelierWarnSeconds of level, Go while level with ChandelierGoSeconds and more left, Off between (spec v5's "Warn in its
        // last 0.7 s" and "Go with >= 1.2 s left" read together, as the climb's file lamps). The chains and the crown frame are
        // pictures up to ChandelierCrownY.
        public static readonly double[] ChandelierZ = { 124.0, 128.9, 133.8 }, ChandelierPhase = { 0.0, -0.6, -1.2 };
        public const double ChandelierX = -8, ChandelierDiameter = 3.8, ChandelierThick = 0.3, ChandelierTop = Terrace, ChandelierGap = 1.1,
                            ChandelierCycle = 6.0, ChandelierLevel = 4.7, ChandelierTilt = 0.4, ChandelierHold = 0.5, ChandelierBack = 0.4,
                            ChandelierAngleMax = 35, ChandelierSlipAngle = 12, ChandelierWarnSeconds = 0.7, ChandelierGoSeconds = 1.2,
                            ChandelierCrownY = 26, ChandelierSlideAssist = 12, ChandelierSlideLimit = 6;
        // R927 (the first full bot runs, 11-29): even at twice the pull no blind runner fell - a deck tips about the way on, so
        // a rider on its turning line hardly moves as it tips, and a pawn walks a 35 deg slope (the ragdoll lab walks 45). As a
        // deck turns steeper than ChandelierSlipAngle it throws every rider once: knocked down ChandelierThrowKnockdown s and
        // pushed ChandelierThrowPush m/s down its slope (ChandelierThrowLift up); a knocked-down body slides off the lowered
        // edge. The throw comes once the deck is steeper than ChandelierThrowAngle (0.22 s into the tilt, 0.92 s after the
        // rim's warning lit), the slide from ChandelierSlipAngle on.
        public const double ChandelierThrowPush = 3, ChandelierThrowLift = 0.5, ChandelierThrowKnockdown = 1.0, ChandelierThrowAngle = 20;

        static double ChU(int k, double t) => Wrap(t + ChandelierPhase[k], ChandelierCycle);

        // Degrees chandelier k is tipped toward -x.
        public static double ChandelierAngle(int k, double t)
        {
            double u = ChU(k, t);
            if (u < ChandelierLevel) return 0;
            u -= ChandelierLevel;
            if (u < ChandelierTilt) return ChandelierAngleMax * Smooth(u / ChandelierTilt);   // peak 131 deg/s: its rim 4.4 m/s
            u -= ChandelierTilt;
            if (u < ChandelierHold) return ChandelierAngleMax;
            u -= ChandelierHold;
            return ChandelierAngleMax * (1 - Smooth(u / ChandelierBack));
        }

        // Seconds the deck still stays level (0 while it is tipped).
        public static double ChandelierLevelFor(int k, double t)
        {
            double u = ChU(k, t);
            return u < ChandelierLevel ? ChandelierLevel - u : 0;
        }

        // Whether a rider keeps its footing: the deck no steeper than ChandelierSlipAngle.
        public static bool ChandelierHolds(int k, double t) => ChandelierAngle(k, t) <= ChandelierSlipAngle;

        public static Cue ChandelierCue(int k, double t)
        {
            double left = ChandelierLevelFor(k, t);
            return left <= 0 ? Cue.Stop : left <= ChandelierWarnSeconds ? Cue.Warn : left >= ChandelierGoSeconds ? Cue.Go : Cue.Off;
        }

        // ------------------------------------------------------------------ V17 treasure carts (safe fork 3, v5 4.3)

        // Two tracks along z over the chasm, one cart each: a deck x CartX0..CartX1 by CartLong by CartThick, top CartTop (flush with
        // both docks), with NoClimb side rims CartRimThick thick and CartRimTall tall along its x edges (its ends open for
        // boarding). A cart shuttles between the south dock (deck z CartSouthZ0..+CartLong, against the terrace's edge) and the
        // north dock (deck CartNorthZ0..ChasmZ1, against the mint landing's) on a CartCycle: docked south CartDock, north
        // CartMove (SortingYardRules.Profile, ramps CartRamp: 3.2 m/s at most), docked north CartDock, south CartMove; track B
        // runs half a cycle after track A (CartPhase). A VaultMover along z carries the riders (IMovingSurface). Dock lamps at
        // both ends of each track: Go while the cart is docked there with more than CartWarnSeconds left, Warn in that last part,
        // Stop while it is away. Rail pictures under each track; a pawn jumping or pushed off falls to the pit, CP7.
        public const int CartSouth = 0, CartNorth = 1;
        public static readonly double[] CartX0 = { 9.0, 15.0 }, CartX1 = { 11.6, 17.6 }, CartPhase = { 0.0, -7.5 };
        public const double CartLong = 3.0, CartThick = 0.3, CartTop = Terrace, CartRimThick = 0.25, CartRimTall = 0.5,
                            CartSouthZ0 = ChasmZ0, CartNorthZ0 = ChasmZ1 - CartLong, CartDock = 2.5, CartMove = 5.0, CartRamp = 1.0,
                            CartWarnSeconds = 1.0, CartCycle = 2 * (CartDock + CartMove);
        public const double CartTravel = CartNorthZ0 - CartSouthZ0;   // 12.8

        // Track k's middle line.
        public static double CartX(int track) => (CartX0[track] + CartX1[track]) / 2;   // 10.3, 16.3

        static double CaU(int track, double t) => Wrap(t + CartPhase[track], CartCycle);

        // 0 at the south dock .. 1 at the north one.
        public static double CartAlong(int track, double t)
        {
            double u = CaU(track, t);
            if (u < CartDock) return 0;
            u -= CartDock;
            if (u < CartMove) return SortingYardRules.Profile(u, CartMove, CartRamp);
            u -= CartMove;
            if (u < CartDock) return 1;
            return 1 - SortingYardRules.Profile(u - CartDock, CartMove, CartRamp);
        }

        // The deck's middle z.
        public static double CartZ(int track, double t) => CartSouthZ0 + CartLong / 2 + CartTravel * CartAlong(track, t);

        // Seconds the cart still stands docked at `end` (CartSouth or CartNorth; 0 while it is not there).
        public static double CartDockedFor(int track, int end, double t)
        {
            double u = CaU(track, t), start = end == CartSouth ? 0 : CartDock + CartMove;
            return u >= start && u < start + CartDock ? start + CartDock - u : 0;
        }

        // Seconds until the cart next docks at `end` (0 while it is there).
        public static double CartDocksIn(int track, int end, double t)
        {
            double u = CaU(track, t), start = end == CartSouth ? 0 : CartDock + CartMove;
            if (u >= start && u < start + CartDock) return 0;
            return u < start ? start - u : CartCycle - u + start;
        }

        public static Cue CartCue(int track, int end, double t)
        {
            double left = CartDockedFor(track, end, t);
            return left <= 0 ? Cue.Stop : left > CartWarnSeconds ? Cue.Go : Cue.Warn;
        }

        // ------------------------------------------------------------------ V18 the minting line's stamp dies (v5 4.6)

        // Three dies across the line's full width (StampAcross x StampAlong x StampTall) at StampZ, their bottoms on the floor (Mint)
        // down and StampDrop over it up, no die over the two pockets between them. The cycle starts at a landing, as the press's:
        // sit, rise (smoothstep), up (its last StampWarnSeconds the warning), fall (u^2 onto the floor: 24 m/s). Die k's events
        // come k x StampWaveSeconds later (StampPhase: the wave moves on with the walker, pocket to pocket - faster than anyone
        // walks, so the line asks for a wait). The hit is the crown press's crush: one shell per die reaching StampCrushBeyond
        // round it and StampCrushBelow under it, knocking down (StampKnockdown) and pushing StampCrushPush out of the die's z band
        // toward the nearer side (alongShare 0), the die box solid, let through. The floor band lamps under each die: Stop while
        // it falls, sits or rises, Warn in the up hold's last StampWarnSeconds, Go otherwise. Coin blanks on the floor, the
        // stamping frame and the fly-wheels above are pictures.
        public static readonly double[] StampZ = { 161.25, 166.25, 171.25 };
        public const double StampAcross = MintLineX1 - MintLineX0, StampAlong = 2.5, StampTall = 1.2, StampDrop = 3.0, StampCycle = 3.8,
                            StampSit = 0.35, StampRise = 1.0, StampUp = 2.2, StampFall = 0.25, StampWarnSeconds = 0.6,
                            StampWaveSeconds = 1.2, StampCrushBeyond = PressCrushBeyond, StampCrushBelow = PressCrushBelow,
                            StampCrushPush = PressCrushPush, StampKnockdown = PressKnockdown;

        public static double StampPhase(int k) => -k * StampWaveSeconds;

        static double SU(int k, double t) => Wrap(t + StampPhase(k), StampCycle);

        public static PressStage StampAt(int k, double t)
        {
            double s = SU(k, t);
            if (s < StampSit) return PressStage.Down;
            if (s < StampSit + StampRise) return PressStage.Rising;
            if (s < StampCycle - StampFall - StampWarnSeconds) return PressStage.Up;
            return s < StampCycle - StampFall ? PressStage.Warning : PressStage.Falling;
        }

        // 1 on the floor .. 0 up.
        public static double StampLowered(int k, double t)
        {
            double s = SU(k, t);
            if (s < StampSit) return 1;
            if (s < StampSit + StampRise) return 1 - Smooth((s - StampSit) / StampRise);
            double f = s - (StampCycle - StampFall);
            if (f < 0) return 0;
            double u = f / StampFall;
            return u * u;
        }

        // The die's bottom over the line's floor.
        public static double StampBottom(int k, double t) => StampDrop * (1 - StampLowered(k, t));

        // Whether a standing piece under die k is clear of its crush (the die's bottom PressHeadroom over the floor and more).
        public static bool StampClear(int k, double t) => StampBottom(k, t) >= PressHeadroom;

        // Seconds die k's crush stays clear of a standing piece from t (0.01 s steps; 0 while it is not, a whole cycle if always).
        public static double StampClearFor(int k, double t)
        {
            if (!StampClear(k, t)) return 0;
            for (double s = 0.01; s < StampCycle; s += 0.01) if (!StampClear(k, t + s)) return s;
            return StampCycle;
        }

        // The z band within which a body (BodyHalf either way of its middle) meets die k's crush.
        public static double StampBandZ0(int k) => StampZ[k] - StampAlong / 2 - StampCrushBeyond - BodyHalf;

        public static double StampBandZ1(int k) => StampZ[k] + StampAlong / 2 + StampCrushBeyond + BodyHalf;

        // Whether a body whose middle steps onto die k's band now and crosses it at v stays clear of the crush: every 0.01 s from
        // the band's south line to its north line, and at the end.
        public static bool StampSafeToCross(int k, double t, double v)
        {
            double cross = (StampBandZ1(k) - StampBandZ0(k)) / Math.Max(v, 1e-3);
            for (double s = 0; s < cross; s += 0.01) if (!StampClear(k, t + s)) return false;
            return StampClear(k, t + cross);
        }

        // The floor band lamp under die k.
        public static Cue StampCue(int k, double t)
        {
            var stage = StampAt(k, t);
            return stage == PressStage.Up ? Cue.Go : stage == PressStage.Warning ? Cue.Warn : Cue.Stop;
        }

        // The pocket after die i (i = 0, 1): no die over it.
        public static double StampPocketZ0(int i) => StampZ[i] + StampAlong / 2;

        public static double StampPocketZ1(int i) => StampZ[i + 1] - StampAlong / 2;

        // ------------------------------------------------------------------ V19 the scale pans (v5 4.7)

        // Two round pans in the scale room (centres PanX, PanZ; a PanDiameter deck PanThick thick) rise from PanDownTop (a 0.25 m step
        // up from the room's floor: the pawn's own step-up, PawnRushPhysicsParams.stepUpHeight, so a pawn walks on - the spec's
        // 0.3 m lip took a jump; down, the deck's underside sits 0.05 m inside its hole) to PanUpTop (flush with the balcony, their
        // north edges 0.2 m short of it) and back on a PanCycle: down PanDown, rise PanRise (smoothstep), up PanUp, descend
        // PanDescend (smoothstep; 1.42 s, not the spec's 1.4, so the 3.75 m drop stays under 4 m/s - 0.02 s off the down hold's
        // 2.6 to keep the 8 s cycle); pan B runs half a cycle
        // after pan A (PanPhase). Each deck rides a NoClimb column of its own diameter that always fills its footprint below it
        // (round holes in the floor let the columns through), PanColumnLong from the deck's top down, so its foot stays a metre under
        // the room's floor even with the pan up: nothing stands under a raised pan and no hole ever opens. Board while
        // a pan is down, step off north onto the balcony through its landing (|x - PanX| <= PanLandingHalf, where the gap to the
        // round edge is 0.2..0.48 m) while it is up. The rim riding each pan: Stop while it moves, Warn in the last PanWarnSeconds
        // of a hold, Go otherwise. The great balance beam above, tilting with the pans, and the chains are pictures.
        public static readonly double[] PanX = { -3.2, 3.2 }, PanPhase = { 0.0, -4.0 };
        public const double PanZ = 180, PanDiameter = 4.6, PanThick = 0.3, PanDownTop = Mint + 0.25, PanUpTop = Finale, PanCycle = 8.0,
                            PanDown = 2.58, PanRise = 2.0, PanUp = 2.0, PanDescend = 1.42, PanWarnSeconds = 0.8, PanLandingHalf = 1.1,
                            PanColumnLong = PanUpTop - Mint + 1;

        static double PaU(int p, double t) => Wrap(t + PanPhase[p], PanCycle);

        // The deck's top.
        public static double PanTop(int p, double t)
        {
            double u = PaU(p, t), rise = PanUpTop - PanDownTop;
            if (u < PanDown) return PanDownTop;
            u -= PanDown;
            if (u < PanRise) return PanDownTop + rise * Smooth(u / PanRise);   // peak 2.81 m/s up
            u -= PanRise;
            if (u < PanUp) return PanUpTop;
            u -= PanUp;
            return PanUpTop - rise * Smooth(u / PanDescend);   // peak 3.96 m/s down, 11.2 m/s2 at most: riders stay on
        }

        // Seconds the pan still sits down (0 while it is not down).
        public static double PanBoardFor(int p, double t)
        {
            double u = PaU(p, t);
            return u < PanDown ? PanDown - u : 0;
        }

        // Seconds the pan still stands up (0 while it is not up).
        public static double PanUpFor(int p, double t)
        {
            double u = PaU(p, t) - PanDown - PanRise;
            return u >= 0 && u < PanUp ? PanUp - u : 0;
        }

        public static Cue PanCue(int p, double t)
        {
            double still = PanBoardFor(p, t) + PanUpFor(p, t);
            return still <= 0 ? Cue.Stop : still <= PanWarnSeconds ? Cue.Warn : Cue.Go;
        }

        // ------------------------------------------------------------------ V10' the round vault door (v5 4.8: R725's time-lock door, scaled)

        // The door wall round a circular opening (radius DoorOpeningRadius, its centre DoorCentreAbove over the floor on the
        // corridor's middle line, so its bottom touches the floor), closed by a disc (DoorRadius, DoorThick) that rolls DoorTravel
        // east into a pocket in the wall (x DoorPocketX0..DoorPocketX1) and back, turning as it rolls. The period starts as the
        // disc starts rolling open, toward +x: roll open, open, roll shut, shut (DoorShutHold). Passable while DoorPassWidth is
        // clear DoorPassHeight over the floor (a standing piece walking the middle line then clears the disc); the countdown lamps
        // "3 · 2 · 1" over the door through the last three seconds before, the closing warning through the passable time's last
        // DoorClosingWarnSeconds. The closing disc's shove (a translate-only sibling mover, as R725's) pushes anyone in the doorway
        // out along -+z (alongShare 0), DoorShovePush at most and DoorShoveLift up, never a knockdown, and lets them through as the
        // door leaves' shoveThrough, so it never pins.
        public const double DoorPeriod = 10, DoorRoll = 1.0, DoorRollRamp = 0.25, DoorOpenHold = 4.0, DoorRadius = 2.8, DoorThick = 0.4,
                            DoorOpeningRadius = 2.4, DoorCentreAbove = DoorOpeningRadius, DoorPocketX0 = DoorOpeningRadius, DoorPocketX1 = 8.0,
                            DoorTravel = DoorPocketX0 + DoorRadius, DoorPassWidth = 2.5, DoorPassHeight = 1.0, DoorClosingWarnSeconds = 1.0,
                            DoorShovePush = 4.5, DoorShoveLift = 0.5;
        public const double DoorZ = (DoorWallZ0 + DoorWallZ1) / 2;   // 187.5
        public static double DoorShutHold => DoorPeriod - DoorOpenHold - 2 * DoorRoll;   // 4.0

        // 0 shut .. 1 rolled open.
        public static double DoorOpen(double t)
        {
            double u = Wrap(t, DoorPeriod);
            if (u < DoorRoll) return SortingYardRules.Profile(u, DoorRoll, DoorRollRamp);   // 6.9 m/s cruise
            u -= DoorRoll;
            if (u < DoorOpenHold) return 1;
            u -= DoorOpenHold;
            if (u < DoorRoll) return 1 - SortingYardRules.Profile(u, DoorRoll, DoorRollRamp);
            return 0;
        }

        // The doorway's clear width DoorPassHeight over the floor: the opening's chord there, less what the disc's chord covers.
        public static double DoorClearWidth(double t)
        {
            double y = DoorPassHeight - DoorCentreAbove;
            double half = Math.Sqrt(DoorOpeningRadius * DoorOpeningRadius - y * y);   // 1.95
            double chord = Math.Sqrt(DoorRadius * DoorRadius - y * y);                // 2.43
            return Math.Max(0, Math.Min(half, DoorTravel * DoorOpen(t) - chord) + half);
        }

        // Seconds into the period from which, and until which, the clear width is at least DoorPassWidth.
        public static readonly double DoorPassableStart = FindPassableStart();
        public static double DoorPassableEnd => 2 * DoorRoll + DoorOpenHold - DoorPassableStart;

        static double FindPassableStart()
        {
            double lo = 0, hi = DoorRoll;
            for (int k = 0; k < 60; k++)
            {
                double mid = (lo + hi) / 2;
                if (DoorClearWidth(mid) >= DoorPassWidth) hi = mid;
                else lo = mid;
            }
            return hi;
        }

        // Seconds the door stays passable (0 while it is not).
        public static double DoorPassableFor(double t)
        {
            double u = Wrap(t, DoorPeriod);
            return u >= DoorPassableStart && u < DoorPassableEnd ? DoorPassableEnd - u : 0;
        }

        // Seconds until the door is next passable (0 while it is).
        public static double DoorOpensIn(double t)
        {
            double u = Wrap(t, DoorPeriod);
            return u < DoorPassableStart ? DoorPassableStart - u : u < DoorPassableEnd ? 0 : DoorPeriod - u + DoorPassableStart;
        }

        // 3, 2, 1 through the last three seconds before the door is passable, 0 otherwise.
        public static int DoorCountdown(double t)
        {
            double w = DoorOpensIn(t);
            return w > 0 && w <= 3 ? (int)Math.Ceiling(w) : 0;
        }

        // The last DoorClosingWarnSeconds of the passable time.
        public static bool DoorClosingWarn(double t)
        {
            double u = Wrap(t, DoorPeriod);
            return u >= DoorPassableEnd - DoorClosingWarnSeconds && u < DoorPassableEnd;
        }

        // The countdown signs' text and look (R725's): the digits in ink (Off), "닫힘" in Warn while closing, "열림" in Go while
        // passable, nothing otherwise.
        public static string DoorSign(double t, out Cue look)
        {
            int n = DoorCountdown(t);
            if (n > 0)
            {
                look = Cue.Off;
                return n.ToString();
            }
            if (DoorClosingWarn(t))
            {
                look = Cue.Warn;
                return "닫힘";
            }
            if (DoorPassableFor(t) > 0)
            {
                look = Cue.Go;
                return "열림";
            }
            look = Cue.Off;
            return "";
        }

        // Countdown lamp n (1..3) over the door: dark while the door is shut more than three seconds off, red while the
        // countdown stands at n or above (three, then two, then one lit), all green while passable, all warning through the
        // closing warning.
        public static Cue DoorLampCue(int n, double t)
        {
            if (DoorPassableFor(t) > 0) return DoorClosingWarn(t) ? Cue.Warn : Cue.Go;
            return DoorCountdown(t) >= n ? Cue.Stop : Cue.Off;
        }

        // ------------------------------------------------------------------ V20 the chess trap board (v5 4.9)

        // The board BoardX0..BoardX1 by BoardZ0..BoardZ1 at Finale: BoardFiles files (x in BoardSquare steps, file 1 west) by
        // BoardRanks ranks (z in BoardSquare steps, rank 1 south). Ranks 1 and 8 are fixed floor; ranks 2..7 are 48 tiles BoardTile
        // x BoardTileThick x BoardTile, each on a VaultMover turning down BoardTileDegrees about its west edge. Every BoardPeriod
        // one pattern n (BoardPatternAt) runs: the warning (the tiles' rims blink), the open stroke, the open hold, the close
        // stroke, the rest (smoothstep strokes). Its kind and centre come from a fixed integer hash of n (SeededSchedule.Hash
        // with BoardSalt, no random and no seed: every PC and every round alike): a rook's rank (one of ranks 2..7,
        // BoardShareRookRank of the patterns and never two in a row), a rook's file (one file across ranks 2..7), a bishop's
        // diagonals through a centre square in ranks 2..7 (the centre too), a knight's squares round a centre within ranks 2..7
        // (the centre too). Every open tile keeps a shut one beside it, so a warned pawn steps off in the warning even at a
        // run. A fall respawns at CP9 from the board's own kill volume. Each tile's rim: Warn while warned, Stop while it opens,
        // hangs open or closes, Off otherwise.
        public const int BoardFiles = 8, BoardRanks = 8;
        public const double BoardX0 = -CorridorHalf, BoardX1 = CorridorHalf, BoardZ0 = DoorWallZ1, BoardZ1 = 200, BoardSquare = 1.5,
                            BoardTile = 1.48, BoardTileThick = 0.3, BoardTileDegrees = 90, BoardWallTop = 18, BoardPeriod = 3.2,
                            BoardWarn = 0.9, BoardOpenStroke = 0.25, BoardOpenHold = 1.15, BoardCloseStroke = 0.25, BoardRest = 0.65,
                            BoardPhase = 0, BoardShareRookRank = 0.20, BoardShareRookFile = 0.25, BoardShareBishop = 0.30,
                            BoardShareKnight = 0.25;
        public const uint BoardSalt = 0x52564231;   // "RVB1"

        public enum BoardKind { RookRank, RookFile, Bishop, Knight }

        // A pattern: its kind and centre square (a rook's rank only its Rank, a rook's file only its File).
        public struct BoardMove
        {
            public BoardKind Kind;
            public int File, Rank;
        }

        // A square's middle, and the square under a point (0 off the board).
        public static double BoardSquareX(int file) => BoardX0 + BoardSquare * (file - 0.5);

        public static double BoardSquareZ(int rank) => BoardZ0 + BoardSquare * (rank - 0.5);

        public static int BoardFileAt(double x) => x < BoardX0 || x > BoardX1 ? 0 : Math.Min(BoardFiles, (int)Math.Floor((x - BoardX0) / BoardSquare) + 1);

        public static int BoardRankAt(double z) => z < BoardZ0 || z > BoardZ1 ? 0 : Math.Min(BoardRanks, (int)Math.Floor((z - BoardZ0) / BoardSquare) + 1);

        // Whether rank r is tiles (2..7) rather than fixed floor (1 and 8).
        public static bool BoardTileRank(int rank) => rank >= 2 && rank <= BoardRanks - 1;

        // The pattern running at t, and how far into its BoardPeriod. The number is taken from the wrapped time, not floored from a
        // division, so the two agree at a pattern's very edge on a Unix-scale clock too.
        public static long BoardPatternAt(double t)
        {
            double s = t + BoardPhase;
            return (long)Math.Round((s - Wrap(s, BoardPeriod)) / BoardPeriod);
        }

        public static double BoardPatternTime(double t) => Wrap(t + BoardPhase, BoardPeriod);

        static uint BoardHash(long n, uint salt) => SeededSchedule.Hash(unchecked((uint)n), unchecked((uint)(n >> 32)) ^ salt);

        static double BoardUnit(uint h) => (h >> 8) / 16777216.0;

        // The kind drawn for n before the "never two rook ranks in a row" rule: the rook's rank drawn a little more often
        // (BoardRookRankDraw) so that after the rule it is BoardShareRookRank of the patterns; the others in their shares' ratio.
        static readonly double BoardRookRankDraw = (1 - Math.Sqrt(1 - 4 * BoardShareRookRank)) / 2;   // p (1 - p) = 0.2: 0.276

        static BoardKind BoardOther(double u)
        {
            double rest = BoardShareRookFile + BoardShareBishop + BoardShareKnight;
            return u < BoardShareRookFile / rest ? BoardKind.RookFile : u < (BoardShareRookFile + BoardShareBishop) / rest ? BoardKind.Bishop : BoardKind.Knight;
        }

        static BoardKind BoardDrawn(long n)
        {
            double u = BoardUnit(BoardHash(n, BoardSalt));
            return u < BoardRookRankDraw ? BoardKind.RookRank : BoardOther((u - BoardRookRankDraw) / (1 - BoardRookRankDraw));
        }

        // Pattern n: a rook's rank drawn right after one is redrawn among the other kinds.
        public static BoardMove BoardPattern(long n)
        {
            var kind = BoardDrawn(n);
            if (kind == BoardKind.RookRank && BoardDrawn(n - 1) == BoardKind.RookRank) kind = BoardOther(BoardUnit(BoardHash(n, BoardSalt ^ 0x9E3779B9u)));
            uint h = BoardHash(n, BoardSalt + 1);
            return new BoardMove { Kind = kind, File = 1 + (int)(h % BoardFiles), Rank = 2 + (int)((h >> 8) % (BoardRanks - 2)) };
        }

        // Whether pattern m opens the tile at (file, rank).
        public static bool BoardOpens(BoardMove m, int file, int rank)
        {
            if (!BoardTileRank(rank) || file < 1 || file > BoardFiles) return false;
            int df = Math.Abs(file - m.File), dr = Math.Abs(rank - m.Rank);
            switch (m.Kind)
            {
                case BoardKind.RookRank: return rank == m.Rank;
                case BoardKind.RookFile: return file == m.File;
                case BoardKind.Bishop: return df == dr;
                default: return df == 0 && dr == 0 || df == 1 && dr == 2 || df == 2 && dr == 1;
            }
        }

        // How many tiles pattern m opens.
        public static int BoardOpenCount(BoardMove m)
        {
            int n = 0;
            for (int f = 1; f <= BoardFiles; f++)
                for (int r = 1; r <= BoardRanks; r++)
                    if (BoardOpens(m, f, r)) n++;
            return n;
        }

        // 0 shut .. 1 hanging open, u seconds into a pattern's period, for a tile the pattern opens.
        public static double BoardStroke(double u)
        {
            if (u < BoardWarn) return 0;
            u -= BoardWarn;
            if (u < BoardOpenStroke) return Smooth(u / BoardOpenStroke);
            u -= BoardOpenStroke;
            if (u < BoardOpenHold) return 1;
            u -= BoardOpenHold;
            return u < BoardCloseStroke ? 1 - Smooth(u / BoardCloseStroke) : 0;
        }

        // 0 shut .. 1 hanging open (the tile's turn is BoardTileDegrees times it).
        public static double BoardTileOpen(int file, int rank, double t) =>
            BoardOpens(BoardPattern(BoardPatternAt(t)), file, rank) ? BoardStroke(BoardPatternTime(t)) : 0;

        // Whether the tile is warned now (the pattern opens it, its warning running).
        public static bool BoardTileWarn(int file, int rank, double t) =>
            BoardPatternTime(t) < BoardWarn && BoardOpens(BoardPattern(BoardPatternAt(t)), file, rank);

        // Whether the tile is moving or open now (the open stroke to the close stroke's end).
        public static bool BoardTileAway(int file, int rank, double t)
        {
            double u = BoardPatternTime(t);
            return u >= BoardWarn && u < BoardWarn + BoardOpenStroke + BoardOpenHold + BoardCloseStroke
                   && BoardOpens(BoardPattern(BoardPatternAt(t)), file, rank);
        }

        public static Cue BoardCue(int file, int rank, double t) =>
            BoardTileWarn(file, rank, t) ? Cue.Warn : BoardTileAway(file, rank, t) ? Cue.Stop : Cue.Off;

        // Seconds the square at (file, rank) stays shut from t - until its tile next starts to open, looking BoardLookPatterns
        // patterns on (0 while it is away; a fixed square, or none opening it in that time: the whole look).
        public const int BoardLookPatterns = 8;

        public static double BoardShutFor(int file, int rank, double t)
        {
            if (!BoardTileRank(rank)) return BoardLookPatterns * BoardPeriod;
            long n = BoardPatternAt(t);
            double u = BoardPatternTime(t);
            if (BoardOpens(BoardPattern(n), file, rank))
            {
                if (u < BoardWarn) return BoardWarn - u;
                if (u < BoardWarn + BoardOpenStroke + BoardOpenHold + BoardCloseStroke) return 0;
            }
            for (int k = 1; k < BoardLookPatterns; k++)
                if (BoardOpens(BoardPattern(n + k), file, rank)) return k * BoardPeriod - u + BoardWarn;
            return BoardLookPatterns * BoardPeriod;
        }

        // ------------------------------------------------------------------ fork models

        // For the Core tests and the bots' report; not used in play. Ideal play at speed v from clock t0, as the bots' times count
        // the forks (spec v5 6): fork 1 from the forecourt's edge to J1 (the coins: the lane's take-off to its landing; the low
        // path: its mouth on its middle line to the stair's top); fork 2 from a J1 arrival (ForkTwoFrom*: the east and west coin
        // landings, the wing) to crossing z ForkTwoEndZ (the terrace's north edge, the common end); fork 3 from the terrace's
        // north edge at the branch's own way on (the hips BodyHalf short of it: the chandeliers' lip, a cart dock) to standing on
        // the mint landing (the hips BodyHalf on), so the waits at the edge are in. The walks along the terrace to the lip or a
        // dock lie outside fork 3; the gallery's rolls (seeded per round) are not in fork 2's safe branch.
        // R927 (first build of these rules): at a run spec v3's layout came out with the safe branch 1.3 s faster than the risky
        // one, 7.4 s at a sprint. c4 turns it round at a run - from the east coin landing to z 121 the safe branch is 2.7 s the
        // slower, short of spec v5 7's 3 s for the careful bot - but not at a full sprint (5.7 s the quicker: these models' sprint
        // has no stamina limit). The Core test "Royal vault fork balance" prints the numbers.
        public enum Mishap { None, HammerKnockdown, DrawerSweep, ChandelierSlide }

        public const double ForkTwoEndZ = TerraceZ1;
        public static readonly double[] ForkTwoFromX = { TowerLaneX, -TowerLaneX, LowPathX }, ForkTwoFromZ = { 49.3, 49.3, Stair1Z1 };
        public static readonly string[] ForkTwoFromName = { "coins east", "coins west", "wing" };

        // The coins: along the lane's line at v, each hop the moment the hips reach the take-off edge, waiting there (0.01 s
        // steps) while a hop off a piston row or onto one would not work (TowerHopOk) or, off row KeyRow, the key would meet the
        // crossing (KeyHopClear). The fixed hops cost nothing over the run.
        public static double ForkOneCoinsSeconds(double t0, double v, int side = SideEast)
        {
            double t = t0, z = TowerFieldZ0;
            for (int k = TowerRest; k <= TowerCount; k++)
            {
                double edge = TowerFarZ(k);
                t += (edge - z) / v;
                z = edge;
                for (int n = 0; n < 2000 && !CoinHopGoes(k, side, t, v); n++) t += 0.01;
            }
            return t + (TowerFieldZ1 - z) / v - t0;
        }

        // Whether a run hop off row k on lane `side` pressed at t at v lands (TowerHopOk) and, off row KeyRow, clears the key.
        public static bool CoinHopGoes(int k, int side, double t, double v) => TowerHopOk(k, side, t, v) && (k != KeyRow || KeyHopClear(side, t, v));

        // The low path: over the belt (to LowBeltZ1) at the ground speed v + LowBeltSpeed, waiting in place (treading the belt);
        // each bar crossed while it holds still - jumped low if the jump window is open at that speed (BarJumpWindow), else under
        // the high pose only; each door through the half whose leaves stay clear of a body walking that half's middle through
        // the leaves' whole sweep (the hinge line to the parked leaves' free end); stair 1 walked along its slope.
        public static double ForkOneLowSeconds(double t0, double v)
        {
            double x = LowPathX, z = LowPathZ0, t = t0;
            for (int k = 0; k < BarZ.Length; k++)
            {
                double g = LowPathGroundSpeed(BarZ[k], v), line = BarZ[k] - BarPassHalf, cross = 2 * BarPassHalf / g;
                BarJumpWindow(g, out double lo, out double hi);
                bool jump = lo < hi;
                t += (line - z) / LowPathGroundSpeed(line, v);
                for (int n = 0; n < 1000 && (jump ? BarStillFor(k, t) : BarHighFor(k, t)) < cross; n++) t += 0.01;
                t += cross;
                z = BarZ[k] + BarPassHalf;
            }
            if (z < LowBeltZ1)
            {
                t += (LowBeltZ1 - z) / (v + LowBeltSpeed);
                z = LowBeltZ1;
            }
            for (int b = 0; b < BulkheadZ.Length; b++)
            {
                double z0 = BulkheadZ[b] - BulkheadLeafThick / 2 - BodyHalf, z1 = BulkheadZ[b] + BulkheadLeafLength + BodyHalf, cross = (z1 - z0) / v;
                double best = double.MaxValue, bestX = x;
                for (int side = -1; side <= 1; side += 2)
                {
                    double across = side * BulkheadHalfWidth / 2, start = DoorStart(b, across, t + Hyp(LowPathX + across - x, z0 - z) / v, cross);
                    if (start < best)
                    {
                        best = start;
                        bestX = LowPathX + across;
                    }
                }
                t = best + cross;
                x = bestX;
                z = z1;
            }
            return t + (Hyp(LowPathX - x, Stair1Z0 - z) + Stair1Walk) / v - t0;
        }

        // The first time from t at which a body at x (across from the low path's middle) stays clear of door b's leaves for
        // `cross` seconds (0.02 s steps, three cycles at most).
        static double DoorStart(int b, double x, double t, double cross)
        {
            double start = t;
            for (double s = t; s < t + 3 * BulkheadCycle; s += 0.02)
            {
                if (BulkheadBlocked(b, x, s)) start = s + 0.02;
                else if (s >= start + cross) break;
            }
            return start;
        }

        // The shortest way from (ax, az) to (bx, bz) through a mouth x m0..m1 at z mz (60 points along it).
        static double ViaMouth(double ax, double az, double bx, double bz, double m0, double m1, double mz)
        {
            double best = double.MaxValue;
            for (int k = 0; k <= 60; k++)
            {
                double xm = m0 + (m1 - m0) * k / 60.0;
                best = Math.Min(best, Hyp(xm - ax, mz - az) + Hyp(bx - xm, bz - mz));
            }
            return best;
        }

        // Fork 2's risky branch from a J1 arrival (fromX, fromZ): through the walkway's mouth to hammer 1's wait line on the walking
        // line nearest the arrival, into each hammer's zone at the first start that crosses it inside one clear window (the same
        // phase: a wait in the rest cell), across the landing to the file that lets a pawn up the soonest (ClimbSafeToLatch),
        // the climb, from where it stands up to the ledge's middle line, past each roof drawer at its first fully clear pass
        // (R725's shelf rule), over the hop and V2 to the drop opening's middle line, off the edge (carried on at v through the
        // fall) and along the terrace to z ForkTwoEndZ. Mishaps, once each:
        //   HammerKnockdown  at hammer 1 the pawn steps in as the head comes down: thrown off the walkway (v5 3.4) down to the kill
        //                    volume, respawned (KillRespawnSeconds) on CP2, back through the mouth to the wait line, then ideal.
        //   DrawerSweep      at drawer 1 the pawn steps in as its reach comes: carried with the face to the end of its stroke,
        //                    off the open edge, down to the kill volume, respawned on CP3 (c4), to the file that lets it up the
        //                    soonest, the climb again, back to the drawer's wait line, then ideal.
        public static double ForkTwoRiskySeconds(double t0, double v, Mishap mishap = Mishap.None) =>
            ForkTwoRiskySeconds(t0, v, ForkTwoFromX[0], ForkTwoFromZ[0], mishap);

        public static double ForkTwoRiskySeconds(double t0, double v, double fromX, double fromZ, Mishap mishap = Mishap.None)
        {
            double zone = HammerZoneHalf, x0 = WalkX0 + BodyHalf, x1 = WalkX1 - BodyHalf, xh = Clamp(fromX, x0, x1);
            double z = HammerAxleZ[0] - zone, t = t0 + ViaMouth(fromX, fromZ, xh, z, x0, x1, WalkZ0) / v;
            for (int i = 0; i < HammerAxleZ.Length; i++)
            {
                double line = HammerAxleZ[i] - zone, cross = 2 * zone / v;
                t += (line - z) / v;
                if (mishap == Mishap.HammerKnockdown && i == 0)
                    t += HammerClearFor(0, t) + FallSeconds(Gallery - KillY1) + KillRespawnSeconds
                         + ViaMouth(CheckpointX[2], CheckpointZ[2], xh, line, x0, x1, WalkZ0) / v;
                for (int n = 0; n < 1000 && HammerClearFor(i, t) < cross; n++) t += 0.01;
                t += cross;
                z = HammerAxleZ[i] + zone;
            }
            double fileX = SoonestFile(t, v, xh, z, out double latch);
            t = latch + ClimbSeconds(FaceTop - FaceFoot, 1);
            double wait = DrawerZ[0] - DrawerLong / 2 - BodyHalf - 0.05;
            t += Hyp(ShelfX - fileX, wait - (FaceZ + BodyHalf)) / v;
            z = wait;
            if (mishap == Mishap.DrawerSweep)
            {
                double hit = DrawerHitPhase(0, ShelfX), u = DU(0, t);
                t += u <= hit ? hit - u : DrawerCycle - u + hit;
                t += DrawerRest + DrawerOutSeconds - hit + FallSeconds(Roof - KillY1) + KillRespawnSeconds;
                fileX = SoonestFile(t, v, CheckpointX[3], CheckpointZ[3], out latch);
                t = latch + ClimbSeconds(FaceTop - FaceFoot, 1) + Hyp(ShelfX - fileX, wait - (FaceZ + BodyHalf)) / v;
            }
            t = ShelfWalk(t, v, ref z);
            t += Hyp((DropX0 + DropX1) / 2 - ShelfX, V2Z1 - z) / v;
            double fall = FallSeconds(RoofHigh - Terrace), land = V2Z1 + v * fall;
            return t + fall + Math.Max(0, ForkTwoEndZ - land) / v - t0;
        }

        // From (x, z) on the landing at t across to the face's foot at the file that lets a pawn up the soonest; its middle, and
        // (latch) when the pawn latches there.
        static double SoonestFile(double t, double v, double x, double z, out double latch)
        {
            double best = double.MaxValue, fileX = ClimbFileX(ClimbFiles / 2);
            for (int k = 0; k < ClimbFiles; k++)
            {
                double s = t + Hyp(ClimbFileX(k) - x, ClimbStandZ - z) / v;
                for (int n = 0; n < 1000 && !ClimbSafeToLatch(k, s, 1); n++) s += 0.01;
                if (s < best)
                {
                    best = s;
                    fileX = ClimbFileX(k);
                }
            }
            latch = best;
            return fileX;
        }

        // Where in drawer i's cycle its out stroke's reach first meets a body at x (1 ms steps).
        static double DrawerHitPhase(int i, double x)
        {
            for (double u = DrawerRest; u < DrawerRest + DrawerOutSeconds; u += 0.001)
                if (ShelfX1 - DrawerTravel * SortingYardRules.Profile(u - DrawerRest, DrawerOutSeconds, DrawerRamp) - DrawerShellBeyond < x + BodyHalf) return u;
            return DrawerRest + DrawerOutSeconds;
        }

        // Along the ledge's middle line from z past every drawer, each at its first fully clear pass; z ends behind the last.
        static double ShelfWalk(double t, double v, ref double z)
        {
            for (int i = 0; i < DrawerZ.Length; i++)
            {
                double back = DrawerZ[i] + DrawerLong / 2 + BodyHalf, line = DrawerZ[i] - DrawerLong / 2 - BodyHalf - 0.05;
                if (z < line)
                {
                    t += (line - z) / v;
                    z = line;
                }
                for (int k = 0; k < 2000 && !ShelfPassClear(i, t, z, back, v); k++) t += 0.01;
                t += (back - z) / v;
                z = back;
            }
            return t;
        }

        static bool ShelfPassClear(int i, double t, double z, double back, double v)
        {
            double front = DrawerZ[i] - DrawerLong / 2 - BodyHalf;
            for (double s = 0; z + v * s < back; s += 0.01) if (z + v * s > front && DrawerReachX(i, t + s) < ShelfX + BodyHalf) return false;
            return true;
        }

        // Fork 2's safe branch from a J1 arrival: to the bridge's mouth on J1's east edge (at the z nearest the arrival), over the
        // bridge against its belt, across the court to the press's wait line on the line of the leaf row it will take (the
        // leaves' inner edge, StripRowX), the first safe start (PressSafeToCross), through the band onto the strip, along it
        // (StripWalk), across landing 2 onto stair 2's width, up stair 2, along the gallery and the terrace to z ForkTwoEndZ -
        // whichever row is the sooner.
        public static double ForkTwoSafeSeconds(double t0, double v) => ForkTwoSafeSeconds(t0, v, ForkTwoFromX[0], ForkTwoFromZ[0]);

        public static double ForkTwoSafeSeconds(double t0, double v, double fromX, double fromZ)
        {
            double zb = Clamp(fromZ, BridgeZ0 + BodyHalf, BridgeZ1 - BodyHalf), t = t0 + Hyp(BridgeX0 - fromX, zb - fromZ) / v;
            t += BeltRideSeconds(BeltBridge, t, v, BeltLength(BeltBridge));
            double wait = PressBandZ0 - BodyHalf, cross = (PressBandZ1 - PressBandZ0) / v, best = double.MaxValue;
            for (int row = 0; row < 2; row++)
            {
                double s = t + Hyp(StripRowX(row) - BridgeX1, wait - zb) / v;
                for (int n = 0; n < 1000 && !PressSafeToCross(s, cross); n++) s += 0.01;
                s = StripWalk(s + (StripZ0 - wait) / v, v, row, out int end);
                double dx = Math.Max(0, Stair2X0 + BodyHalf - StripRowX(end));
                best = Math.Min(best, s + (Hyp(dx, Landing2Z1 - StripZ1) + Stair2Walk + (ForkTwoEndZ - Stair2Z1)) / v);
            }
            return best - t0;
        }

        // A row's walking line: the leaves' inner edge, a body clear of the belt.
        public static double StripRowX(int row) => row == 0 ? StripBeltX0 - BodyHalf : StripBeltX1 + BodyHalf;

        // From the strip's mouth on row `row` at t: along the row while it stays flat, across the belt to the other row at the
        // last moment that gets the body off before the lift (the belt carrying it back while its hips are over it), and so on
        // to the strip's end, on row `end`. At the mouth a row about to lift is swapped for the other along the court's edge.
        static double StripWalk(double t, double v, int row, out int end)
        {
            double z = StripZ0, leave = 2 * BodyHalf / v, belt = StripBeltX1 - StripBeltX0, across = (belt + 2 * BodyHalf) / v;
            if (PlateFlatFor(row, t) <= leave + 0.05)
            {
                t += across;
                row = 1 - row;
            }
            for (int n = 0; n < 50; n++)
            {
                double left = PlateFlatFor(row, t), need = (StripZ1 - z) / v;
                if (left >= need)
                {
                    end = row;
                    return t + need;
                }
                double go = Math.Max(0, left - leave - 0.05);
                t += go + across;
                z += v * go + BeltSpeed(BeltStrip, t) * belt / v;
                row = 1 - row;
            }
            end = row;
            return t;
        }

        // Fork 3's risky branch: from the launch lip (the hips BodyHalf short of ChasmZ0 on the line ChandelierX) at t0 over the
        // three decks to standing on the mint landing (the hips BodyHalf past ChasmZ1), at v, jumping each gap at its far edge
        // and waiting on the lip or near a deck's far edge, never over a deck while it will not hold (ChandelierHolds): the
        // earliest landing over every way of waiting, on a 0.01 s grid ForkThreeLook seconds long. Mishap:
        //   ChandelierSlide  the pawn is on chandelier 1 as it tips: it slides off with the tilt, down to the kill volume,
        //                    respawns (KillRespawnSeconds) on CP7, walks back to the lip, then ideal.
        public const double ForkThreeLook = 30;

        public static double ForkThreeRiskySeconds(double t0, double v, Mishap mishap = Mishap.None)
        {
            if (mishap == Mishap.ChandelierSlide)
            {
                // on the deck's middle as its next tilt starts, off with the tilt
                double on = t0 + (ChandelierZ[0] - (ChasmZ0 - BodyHalf)) / v, u = ChU(0, on);
                double tip = on + (u < ChandelierLevel ? ChandelierLevel - u : ChandelierCycle - u + ChandelierLevel);
                double back = tip + ChandelierTilt + FallSeconds(ChandelierTop - KillY1) + KillRespawnSeconds
                              + Hyp(ChandelierX - CheckpointX[7], ChasmZ0 - BodyHalf - CheckpointZ[7]) / v;
                return back + ForkThreeRiskySeconds(back, v) - t0;
            }
            const double dt = 0.01;
            int steps = (int)Math.Round(ForkThreeLook / dt), decks = ChandelierZ.Length;
            // holdsTo[k][i]: the last grid step j >= i to which deck k holds all the way from step i (i - 1: it does not at i).
            var holdsTo = new int[decks][];
            for (int k = 0; k < decks; k++)
            {
                holdsTo[k] = new int[steps + 1];
                for (int i = steps; i >= 0; i--)
                    holdsTo[k][i] = !ChandelierHolds(k, t0 + i * dt) ? i - 1 : i == steps ? steps : holdsTo[k][i + 1];
            }
            // The waiting spots: the lip, then each deck's far part (BodyHalf inside its far edge); the hips over deck k from its
            // near edge to its far edge.
            double half = ChandelierDiameter / 2, lip = ChasmZ0 - BodyHalf, landing = ChasmZ1 + BodyHalf;
            var ready = new bool[steps + 1];
            for (int i = 0; i <= steps; i++) ready[i] = true;
            double from = lip;
            for (int k = 0; k < decks; k++)
            {
                double near = ChandelierZ[k] - half, far = ChandelierZ[k] + half, spot = far - BodyHalf;
                int toNear = (int)Math.Ceiling((near - from) / v / dt - 1e-9), toSpot = (int)Math.Ceiling((spot - from) / v / dt - 1e-9);
                int offPrev = k == 0 ? 0 : (int)Math.Ceiling(BodyHalf / v / dt - 1e-9);   // the hips off the deck before
                var next = new bool[steps + 1];
                for (int i = 0; i + toSpot <= steps; i++)
                {
                    if (!ready[i] || k > 0 && holdsTo[k - 1][i] < i + offPrev) continue;
                    if (holdsTo[k][i + toNear] >= i + toSpot) next[i + toSpot] = true;
                }
                for (int j = 1; j <= steps; j++) if (!next[j] && next[j - 1] && holdsTo[k][j - 1] >= j) next[j] = true;
                ready = next;
                from = spot;
            }
            int off = (int)Math.Ceiling((ChandelierZ[decks - 1] + half - from) / v / dt - 1e-9), toLanding = (int)Math.Ceiling((landing - from) / v / dt - 1e-9);
            for (int i = 0; i + toLanding <= steps; i++)
                if (ready[i] && holdsTo[decks - 1][i] >= i + off) return (i + toLanding) * dt;
            return ForkThreeLook;
        }

        // Fork 3's safe branch: from track A's south dock (the hips BodyHalf short of ChasmZ0 on its middle line) at t0 - or track
        // B's, walked to along the edge - onto the first cart the pawn can step fully onto (its back past the deck's south edge,
        // 2 BodyHalf of walking) before it leaves, the ride (walking on to the deck's north end), and off at the north dock onto
        // the mint landing as it docks: the sooner of the two tracks.
        public static double ForkThreeSafeSeconds(double t0, double v)
        {
            double best = double.MaxValue, step = 2 * BodyHalf / v;
            for (int track = 0; track < CartX0.Length; track++)
            {
                double t = t0 + Math.Abs(CartX(track) - CartX(0)) / v, left = CartDockedFor(track, CartSouth, t), leave;
                if (left >= step) leave = t + left;
                else if (left > 0) leave = t + left + CartCycle;   // too late for this one: the next time round
                else leave = t + CartDocksIn(track, CartSouth, t) + CartDock;
                best = Math.Min(best, leave + CartMove + step);
            }
            return best - t0;
        }
    }
}

using System;

namespace ChessFight.Network
{
    // The Royal Vault, R929: the user's 2026-11-29 changes to R928's bridge and climb - coins that turn faster, stop at random
    // and turn on either way, faster dial hammers, and a climb face of 7 rows x 5 files of drawers that punch at random, 5.6 m
    // tall, which lifts everything after it by 1.6 m - over R928's spec v6 (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v6.md,
    // "one way through": no forks, a narrower hall with bigger paths, gem pendulums over the coin stacks, a bridge of three
    // turning coins under the dial hammers, a gauntlet of drawers and wind jets on the roof and the great scales over the
    // chasm) over R927's spec v5
    // (PAWN_RUSH_ROYAL_VAULT_SPEC_v5.md), whose devices it keeps where v6 is silent - itself over spec v3's concept-art rework
    // (PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md) of R725's grey-box draft for the late obstacle slot (slot 5's drafts, after the
    // observatory). The layout the builder places by, the timing of every machine and the look-ahead queries the cues,
    // validators and bots ask, worked out from numbers alone so every PC moves the vault alike from the shared obstacle clock and
    // the Core tests check it without Unity. The builder, the components, the validators and the bots read these names and never
    // retype a number.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. Entry (0, 0, 0) in the middle of the 12 m
    //           threshold, exit (ExitX, ExitY, ExitZ), exit yaw 0. Tiers Ground 0, Gallery 4, Roof 9.6, Terrace 7.6, Finale 9.6.
    //   flow    one way, no forks (R928): the forecourt; two lanes of coin stacks, their last rows on pistons, under three gem
    //           pendulums; J1, a regroup slab; the bridge of three turning coins with a dial hammer over each seam; the climb
    //           landing and its face, a chest of 35 drawers; the roof's walk past drawers and wind jets from both sides; a drop onto
    //           the terrace; the great scales' four pans over the chasm, moved by their riders' weight; the mint landing; the
    //           coin chute ramp and its rolls up to the balcony; the round vault door; the chess trap board; a level runout, the
    //           open "7" arch and the exit.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. A machine's phase is added to the clock,
    //           Wrap(t + phase): a positive phase makes that machine's events happen earlier. The bridge's coins and the climb's
    //           drawers (R929) run fixed slots whose contents come from a fixed integer hash of the slot's number - still a
    //           function of the clock alone. Only the great scales are not (a StateDrivenMover, HANDOFF rule 7): the authority
    //           steps their state by ScaleStep from their riders' weight and sends it.
    //   cues    one look for every gameplay cue (Cue): Off hidden, Go green ("go now"), Warn red blinking at 4 Hz ("about to
    //           move"), Stop red ("moving or occupied").
    // Trapezoid motions reuse SortingYardRules.Profile, the rolls the grand stair's RollingSchedule. The movement numbers (run,
    // sprint, jump, climb) are the Pawn Rush pawn's; the piece multipliers are ChessPieces'.
    public static partial class RoyalVaultRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        // ------------------------------------------------------------------ frame, tiers and the shell (section frame, metres)

        // R928 (v6 1): no RoofHigh and no tier at 12. R929: the roof is the climb face's top (FaceTop: seven rows of drawers,
        // 9.6), the terrace the walk's 2 m drop under it and the finale the ramp's 2 m rise over that - everything after the
        // wall 1.6 m higher than R928's 8, 6 and 8.
        public const double Ground = 0, Gallery = 4, Roof = FaceTop, Terrace = Roof - 2, Finale = Terrace + 2;
        public const double ExitX = 0, ExitY = Finale, ExitZ = ArchZ1 + 4, StartX = 0, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, BodyHalf = 0.3;
        // The hall (R928: x -13..13, was -22..26): walls WallThick thick outside x HallX0..HallX1 from PitBottom to ShellTop; the
        // south wall (z 0..SouthWallZ1) beside the 12 m entry (|x| > EntryHalf), under a lintel from EntryLintelY (the Mid
        // corridor's lid); the north wall (from NorthWallZ0) beside the mint hall's mouth (|x| > MintHallHalf). The mint hall:
        // stone walls MintHallHalf..+WallThick either side from NorthWallZ0 to the door wall (DoorWallZ0) up to MintHallTop; from
        // there the corridor of the board and the runout, its walls CorridorHalf..+WallThick from the floor (Finale) to
        // BoardWallTop beside the board and to RunoutWallTop beside the runout (the exit floor and the Late corridor's 7.5 m
        // lid). Nothing solid outside z 0..ExitZ but the south walls. MintHallTop, BoardWallTop and RunoutWallTop stand 8, 6
        // and 7.5 m over the finale's floor (v5's heights; R929: up with it to 9.6).
        public const double HallX0 = -13, HallX1 = 13, WallThick = 0.6, EntryHalf = 6, SouthWallZ1 = 0.6, NorthWallZ0 = ChasmZ1 + 6,
                            ShellTop = 30, EntryLintelY = 6.5, MintHallHalf = 8, MintHallTop = Finale + 8, CorridorHalf = 6,
                            RunoutWallTop = Finale + 7.5;
        // The kill volumes (R928, v6 1). The pit: a fall ends in the kill volume x HallX0..HallX1, y KillY0..KillY1, z
        // KillZ0..KillZ1 (the hall's footprint and on under the mint hall to the board) and respawns after KillRespawnSeconds
        // (KillVolume's default); the board has its own right under its tiles (x BoardX0..BoardX1, y BoardKillY0..BoardKillY1, z
        // BoardZ0..BoardZ1) for a quick respawn at CP7; a catch-all lies at CatchY0..PitBottom. Deep-vault dressing is
        // colliderless pictures under DressingTop, its floor picture at DeepFloorY, and nothing flat within ClearBelow under a
        // path.
        // A fallen pawn lands on the coins instead of passing through them while it waits to respawn: unseen solids with
        // their tops at FallFloorY (the coin floor, section y -9 to -8.2) under the pit, and the hoard's shape under the
        // board. Both volumes reach down to KillY0, under that floor, so a body lying there is still held by its volume.
        public const double KillY0 = -10, KillY1 = -4, KillZ0 = SouthWallZ1, KillZ1 = BoardZ0, KillRespawnSeconds = 1.5,
                            BoardKillY0 = KillY0, BoardKillY1 = Finale - 4, PitBottom = -40, CatchY0 = -42, DressingTop = -8,
                            DeepFloorY = -30, ClearBelow = 12, FallFloorY = -8.65;
        // A rail is a 1.2 m NoClimb rail 0.3 m thick, standing just outside the floor edge it guards. R927 (v5 S-F2): every rail
        // wears a NoClimb ridge cap - a square bar of side RailCapSide turned 45 deg about the rail's long axis, centred on the
        // top's middle line (a sloped rail's along its slope) - so no rail top is a flat 0.3 m path. RailCapSide is RailThick /
        // sqrt 2: the cap's half diagonal is the rail's half thickness, so its side corners lie on the top's corners and it
        // overhangs nothing.
        public const double RailTall = 1.2, RailThick = 0.3, RailCapSide = 0.21213;

        // ------------------------------------------------------------------ layout, beat by beat (R928: spec v6 1's table A..M)

        // A Forecourt (CP0): the floor across the hall's full width, the sill under the entry (|x| <= EntryHalf, z
        // 0..ForecourtZ0), the king carpet picture and CP0's reach box across the entry (|x| <= EntryReachHalf, y
        // EntryReachY0..Y1, z ForecourtZ0..EntryReachZ1). The north edge is open for the coin take-offs (|x -+ TowerLaneX| <=
        // TowerTakeoffHalf), railed elsewhere.
        public const double ForecourtX0 = HallX0, ForecourtX1 = HallX1, ForecourtZ0 = SouthWallZ1, ForecourtZ1 = 18;
        public const double CarpetHalf = 5, CarpetZ0 = 4, CarpetZ1 = 12;
        public const double EntryReachHalf = HallX1, EntryReachY0 = 0.3, EntryReachY1 = 3, EntryReachZ1 = 2.6;

        // C J1 (CP2), the regroup slab after the coins (B, V01 and V14'). Openings: the coin landings on the south edge (|x -+
        // TowerLaneX| <= J1LandingHalf) and the bridge's crossing on the north edge (|x| <= BridgeCrossHalf); railed elsewhere,
        // west and east too. Crown circle picture J1Circle*.
        public const double J1X0 = -8, J1X1 = 8, J1Z0 = 60.65, J1Z1 = 66.65;
        public const double J1CircleX = 0, J1CircleZ = (J1Z0 + J1Z1) / 2, J1CircleDiameter = 5;

        // D The coin bridge from J1's north edge to the climb landing's south edge: the three turning coins (BridgeCoin*) under
        // the dial hammers (V04), nothing else over the pit. The dials (pictures riding the hammers' Spinner roots) stand west
        // of the bridge, a metre outside the coins' rims, so they clear every body on the coins (R928: v5's place beside the
        // heads' west ends, x -4, hung a dial over the coins' west parts at head height).
        public const double BridgeZ0 = J1Z1, BridgeZ1 = LandingZ0;
        public const double DialX = BridgeCoinX - BridgeCoinDiameter / 2 - 1, DialDiameter = 7, DialThick = 0.8;

        // E The climb landing (CP3), railed west and east, its south edge open for the bridge's crossing (|x| <= BridgeCrossHalf);
        // the climb face over its north edge is V13's (the edge railed beside the face, FaceX1 < |x|).
        public const double LandingX0 = -6, LandingX1 = 6, LandingZ0 = 94.85, LandingZ1 = 100.85;

        // F The roof, on the vault block (solid from VaultBlockBottom to Roof): the apron (CP4) x ApronX0..ApronX1 over the climb
        // face, railed west, east and north beside the walk; then the walk x RoofWalkX0..RoofWalkX1 to its open north edge
        // RoofZ1 - the gauntlet's cells and joints (RoofCell*, V08 and V21).
        public const double ApronX0 = -5, ApronX1 = 5, ApronZ0 = LandingZ1, ApronZ1 = 103, RoofWalkX0 = -3, RoofWalkX1 = 3,
                            RoofZ1 = 124, VaultBlockBottom = 3;
        public const double RoofWalkX = (RoofWalkX0 + RoofWalkX1) / 2, RoofWalkHalf = (RoofWalkX1 - RoofWalkX0) / 2;   // 0, 3

        // G The terrace (CP5) under the walk's north edge, a Roof - Terrace drop: railed west, east and south (but under the
        // walk's end, where the vault block's north face is a NoClimb wall); its north edge is the chasm's, open only at the two
        // launch lips (|x -+ ScalePanX| <= ScaleLipHalf, gold lips).
        public const double TerraceX0 = -9, TerraceX1 = 9, TerraceZ0 = RoofZ1, TerraceZ1 = 132;

        // H The chasm z ChasmZ0..ChasmZ1 over the hall's width is open pit (falls respawn at CP5), crossed on the great scales'
        // pans (V22). R928 (the user's "점프+슬라이딩" gaps): its length follows the scales - a ScaleGap, a pan, a ScaleGap, a pan, a
        // ScaleGap - and everything north of it with it (the mint landing 6 m, the ramp 12 m, the balcony 5.5 m, the door wall
        // 1 m, the board 12 m, the runout to the arch 11.4 m, the arch 0.6 m, the level 4 m to the exit).
        public const double ChasmZ0 = TerraceZ1, ChasmZ1 = ScaleNorthZ + ScalePanRadius + ScaleGap;

        // I The mint landing (CP6): railed west and east; its south edge open only at the two launch lips, as the terrace's; its
        // north edge is the hall's north wall beside the mint hall's mouth and, inside the mouth, railed beside the ramp's mouth
        // (x RampX0..RampX1).
        public const double MintLandingX0 = -9, MintLandingX1 = 9, MintLandingZ0 = ChasmZ1, MintLandingZ1 = NorthWallZ0;

        // J The coin chute ramp: a walking slope from Terrace to Finale between ridge-capped rails (its rolls are V15's), the
        // pits beside it railed off. R1003 (12-04): 12 -> 9 m, so the balcony is 3 m deeper for the hinged door's swing; the
        // door wall and everything after it stay where they were.
        public const double RampX0 = -4, RampX1 = 4, RampZ0 = MintLandingZ1, RampZ1 = RampZ0 + 9;

        // K The balcony (CP7), the ramp's top: railed on its south edge beside the ramp; then the door wall across the mint hall
        // (x BalconyX0..BalconyX1, z DoorWallZ0..DoorWallZ1, Finale..MintHallTop, NoClimb) round the round vault door (V10').
        // R1003: 5.5 -> 8.5 m deep - the door's leaf swings out over it (DoorSweep 7.3 m from its hinge, 0.95 m out).
        public const double BalconyX0 = -MintHallHalf, BalconyX1 = MintHallHalf, BalconyZ0 = RampZ1, BalconyZ1 = DoorWallZ0,
                            DoorWallZ0 = RampZ1 + 8.5, DoorWallZ1 = DoorWallZ0 + 1;

        // M The runout after the board (L, V20), the arch (piers RunoutHalf..ArchPierX1 either side, lintel ArchLintelY0..Y1,
        // "7" on it - an opening 12 m wide and 6 m tall), the 4 m level and the exit: R690's ending, at Finale.
        public const double RunoutHalf = CorridorHalf, RunoutZ0 = BoardZ1, ArchZ0 = BoardZ1 + 11.4, ArchZ1 = ArchZ0 + 0.6, ArchPierX1 = 7,
                            ArchLintelY0 = Finale + 6, ArchLintelY1 = Finale + 7.5;

        // The metres walked along the ramp and its slope (12.53 deg since R1003, 9.46 before; a walking slope under 19.5 deg).
        public static double RampWalk => Hyp(RampZ1 - RampZ0, Finale - Terrace);   // 9.22
        public static double RampDegrees => Math.Atan((Finale - Terrace) / (RampZ1 - RampZ0)) * 180 / Math.PI;

        // ------------------------------------------------------------------ checkpoints

        // CP0..CP7 (the round makes them 400..407), R928 (v6 1): all shared, their numbers rising along the one way - the
        // forecourt, the coins' rest pair, J1, the climb landing, the roof's apron, the terrace, the mint landing, the balcony.
        // The ground point of each (its respawn spot) and its trigger: a box size of 0 means the trigger covers the whole floor
        // the point stands on (CourseBuilder.CoverFloor over CheckpointFloorX0..X1 by CheckpointFloorZ0..Z1: CP0 the forecourt,
        // with the entry reach box too); otherwise a CheckpointBoxTall box that size centred on the point - CP1's, inside the
        // rest pair's tops and their 3.91 m neck, so a hop that falls short of the rest and drops past its edge does not pass it
        // (v5 B-G2). The stuck-back (StuckWatch.Back) offers the highest-numbered checkpoint the pawn has reached that is not
        // ahead of where it stands along the progress path (v5 S-N1).
        public static readonly double[] CheckpointX = { 0, 0, 0, 0, 0, 0, 0, 0 };
        public static readonly double[] CheckpointY = { Ground, TowerStep * TowerRest, Gallery, Gallery, Roof, Terrace, Terrace, Finale };
        public static readonly double[] CheckpointZ = { 9, 40.45, 63.65, 97.5, 102, 128, (MintLandingZ0 + MintLandingZ1) / 2, (BalconyZ0 + BalconyZ1) / 2 };
        public static readonly double[] CheckpointBoxX = { 0, 4 * TowerLaneX, 0, 0, 0, 0, 0, 0 },
                                        CheckpointBoxZ = { 0, 3.9, 0, 0, 0, 0, 0, 0 };
        public const double CheckpointBoxTall = 3;
        public static readonly double[] CheckpointFloorX0 = { ForecourtX0, 0, J1X0, LandingX0, ApronX0, TerraceX0, MintLandingX0, BalconyX0 },
                                        CheckpointFloorX1 = { ForecourtX1, 0, J1X1, LandingX1, ApronX1, TerraceX1, MintLandingX1, BalconyX1 },
                                        CheckpointFloorZ0 = { ForecourtZ0, 0, J1Z0, LandingZ0, ApronZ0, TerraceZ0, MintLandingZ0, BalconyZ0 },
                                        CheckpointFloorZ1 = { ForecourtZ1, 0, J1Z1, LandingZ1, ApronZ1, TerraceZ1, MintLandingZ1, BalconyZ1 };

        // ------------------------------------------------------------------ beats

        // The thirteen beats A..M (R928, spec v6 1's table), first match wins, min.y near the floor for RoundPrewarm. BeatName is
        // the spec's key (bot reports, CSV columns), BeatLabel the HUD's words; the box is inclusive like SectionBeat. The beats
        // tile the way along z and take the full width of the hall (the mint hall's, the corridor's) there, so a fall is
        // counted to the beat it left; the climb's box takes in the face and 0.6 m past it up to 0.6 m over its top (a climber
        // topping out), the balcony's the door wall. R929: the heights from the tiers (the same boxes over R928's 8 / 6 / 8).
        public const int BeatForecourt = 0, BeatCoins = 1, BeatJ1 = 2, BeatBridge = 3, BeatClimb = 4, BeatRoof = 5, BeatTerrace = 6,
                         BeatScales = 7, BeatMintLanding = 8, BeatRamp = 9, BeatBalcony = 10, BeatBoard = 11, BeatRunout = 12;
        public static readonly string[] BeatName =
        {
            "forecourt", "coins", "j1", "bridge", "climb", "roof", "terrace", "scales", "mintlanding", "ramp", "balcony", "board",
            "runout",
        };
        public static readonly string[] BeatLabel =
        {
            "0 앞뜰", "1 금화 더미와 보석", "쉼터", "2 금화 다리와 망치", "3 서랍장 벽", "3 서랍과 바람", "저울 앞", "4 거대한 저울",
            "조폐소 마루", "5 금화 비탈길", "5 원형 금고문", "5 체스 함정판", "6 7랭크 아치",
        };
        public static readonly double[] BeatX0 =
        {
            HallX0, HallX0, HallX0, HallX0, HallX0, HallX0, HallX0, HallX0, HallX0, -MintHallHalf, -MintHallHalf, BoardX0, -RunoutHalf,
        };
        public static readonly double[] BeatY0 =
        {
            Ground - 1, Ground - 1, Gallery - 1, Gallery - 1, Gallery - 1, Roof - 1, Terrace - 1, Terrace - 2, Terrace - 1, Terrace - 1,
            Finale - 1, Finale - 1, Finale - 1,
        };
        public static readonly double[] BeatZ0 =
        {
            0, ForecourtZ1, J1Z0, BridgeZ0, LandingZ0, FaceZ, TerraceZ0, ChasmZ0, MintLandingZ0, RampZ0, BalconyZ0, BoardZ0, RunoutZ0,
        };
        public static readonly double[] BeatX1 =
        {
            HallX1, HallX1, HallX1, HallX1, HallX1, HallX1, HallX1, HallX1, HallX1, MintHallHalf, MintHallHalf, BoardX1, RunoutHalf,
        };
        public static readonly double[] BeatY1 =
        {
            Ground + 6, Ground + 6, Gallery + 6, Gallery + 8, FaceTop + 0.6, Roof + 4, Terrace + 6, Terrace + 6, Terrace + 6, Finale + 3,
            Finale + 6, Finale + 6, RunoutWallTop,
        };
        public static readonly double[] BeatZ1 =
        {
            ForecourtZ1, J1Z0, J1Z1, BridgeZ1, FaceZ + 0.6, RoofZ1, TerraceZ1, ChasmZ1, MintLandingZ1, RampZ1, DoorWallZ1, BoardZ1, ExitZ,
        };

        // The first beat holding the point, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatName.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }

        // ------------------------------------------------------------------ the progress path

        // P0..P26 (R928, v6 1), one route for both teams (white = black), one polyline up the vault's middle: the forecourt, the
        // east coin lane (P3..P9 on the rows' tops, TowerTop and TowerZ: the Core test holds them to it), J1, the bridge's coins
        // through their centres (P12..P14), the landing, the climb (a vertical leg at the face's foot), the roof's walk and 0.6
        // m on past its north edge, the drop (a vertical leg), the terrace, the scales' spine (P20-P21, RouteChasmLeg: no floor
        // under it, between the pans' columns - an IntendedGap), the mint landing, the ramp, the balcony to the doorway at x 0,
        // the board and the runout. RouteLeg[i] is the beat of the leg from Pi to Pi+1 (ProgressPath's "section of the leg that
        // starts at each point"): every leg is named by its own beat. About 217 m (R929: the climb 1.6 m longer); off the
        // spine the widest gap is the coins'
        // 0.85 m. The board's leg ends on file e's middle (P25, BoardSquareX(5)), not at x 0: that is the 2 cm seam between
        // files d and e, where SectionValidator's one ray down finds no tile (R927); the leg is over file e from rank 2 on.
        public static readonly double[] RouteX =
        {
            0, 0, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, BoardSquareX(5), ExitX,
        };
        public static readonly double[] RouteY =
        {
            Ground, Ground, Ground, .5, 1, 1.5, 2, 2.5, 3, 3.5, Gallery,
            Gallery, Gallery, Gallery, Gallery, Gallery, Gallery, Roof, Roof, Terrace, Terrace, Terrace, Terrace, Finale, Finale, Finale, ExitY,
        };
        public static readonly double[] RouteZ =
        {
            0, 9, 17.6, 21.55, 27.65, 33.45, 40.45, 47.3, 52.575, 57.7, J1Z0 + 0.6,
            BridgeZ0, 71.45, 80.75, 90.05, BridgeZ1, ClimbStandZ, ClimbStandZ, RoofZ1 + 0.6, RoofZ1 + 0.6, ChasmZ0, ChasmZ1, MintLandingZ1, RampZ1,
            DoorZ, BoardZ1, ExitZ,
        };
        public static readonly int[] RouteLeg =
        {
            BeatForecourt, BeatForecourt,
            BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins,
            BeatJ1, BeatBridge, BeatBridge, BeatBridge, BeatBridge, BeatClimb, BeatClimb,
            BeatRoof, BeatTerrace, BeatTerrace, BeatScales, BeatMintLanding, BeatRamp, BeatBalcony, BeatBoard, BeatRunout,
        };
        // The leg over the chasm (P20-P21): the scales' spine between the pans' columns, with no floor under it.
        public const int RouteChasmLeg = 20;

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

        // How far a round rim of radius r falls back from its foremost point, d off its middle line (R928).
        static double RimSetback(double r, double d) => r - Math.Sqrt(Math.Max(0, r * r - d * d));

        // The Warn blink: 4 Hz, the same on every PC.
        public static bool Blink(double t) => ((long)Math.Floor(t * 8.0) & 1) == 0;

        // R929: SplitMix64's finaliser, a fixed hash of (salt, id, n) through it - SplitMix64's n-th output from a seed of
        // (salt, id), for the slots of the bridge's coins and the climb's drawers: no random and no seed, every PC and every
        // round alike - and a hash's top 53 bits as a share of 1.
        static ulong Mix64(ulong z)
        {
            unchecked
            {
                z += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        static ulong VaultHash(ulong salt, int id, long n) => unchecked(Mix64(Mix64(salt + (ulong)id) + (ulong)n * 0x9E3779B97F4A7C15UL));

        static double Unit(ulong h) => (h >> 11) * (1.0 / 9007199254740992.0);

        // R929: the rate of SortingYardRules.Profile (its share a second): rising over the ramp, level, falling over the ramp.
        static double ProfileRate(double t, double seconds, double ramp)
        {
            double s = Math.Max(1e-3, seconds), r = Math.Max(0.0, Math.Min(ramp, s * .5));
            if (t <= 0.0 || t >= s) return 0.0;
            double v = 1.0 / (s - r);
            if (t < r) return v * t / r;
            if (t < s - r) return v;
            return v * (s - t) / r;
        }

        // The Pawn Rush jump and fall (PawnRushPhysicsParams: 4.9 m/s up, gravity x1.4 rising, x1.61 falling), and a landing:
        // a floor hit counts the speed along its normal divided by sqrt(1.4 x 1.15) (RagdollPawn.PawnRushLandingImpact), the
        // speed of the same drop under plain gravity, and LandingKnockdown of it floors the pawn. GetUpSeconds: a Pawn Rush pawn
        // stands and settles in 0.2 s after a knockdown (getUpBlendTime and upSettleTime, 0.1 each).
        public const double Gravity = 9.81, RiseGravity = Gravity * 1.4, FallGravity = RiseGravity * 1.15, JumpUpSpeed = 4.9,
                            LandingKnockdown = 9, GetUpSeconds = 0.2;

        // Seconds in the air landing on a top dh higher (lower: negative).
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

        // R928: the Pawn Rush dive (PawnRushPhysicsParams diveBoost, diveLift, diveMaxSpeed; RagdollPawn.Dive). Pressed in the
        // air it sets the speed along the dive to that speed + DiveBoost (DiveMaxSpeed at most) and adds a quarter of DiveLift
        // to the climb; the body then holds itself flat on its front, falls under the same pull and lands sliding on its chest,
        // the chest DiveChest ahead of the hips. DiveAfter: how soon after take-off a careful player dives - the first 0.12 s
        // still count as the floor (RagdollPawn's coyote time), and a dive from the floor is only a low hop.
        public const double DiveBoost = 3, DiveLift = 2.2, DiveMaxSpeed = 8, DiveAfter = 0.2, DiveChest = 0.4;

        // How far along the hips go until they are back down at `rise` over the take-off (lower: negative), from a jump at v:
        // alone (0 if they never get that high), and diving `after` seconds after take-off (0 the same; a dive pressed after
        // the jump has come down past `rise` changes nothing). In closed form: the bots ask it every physics step.
        public static double JumpReach(double rise, double v) => rise >= JumpApex ? 0 : v * JumpAirSeconds(rise);

        public static double JumpDiveReach(double rise, double v, double after = DiveAfter)
        {
            if (rise >= JumpApex) return 0;
            double a = Math.Max(0, after);
            if (a >= JumpAirSeconds(rise)) return JumpReach(rise, v);
            // The jump's own arc up to the dive.
            double top = JumpUpSpeed / RiseGravity, y, vy;
            if (a <= top)
            {
                y = JumpUpSpeed * a - RiseGravity * a * a / 2;
                vy = JumpUpSpeed - RiseGravity * a;
            }
            else
            {
                double d = a - top;
                y = JumpApex - FallGravity * d * d / 2;
                vy = -FallGravity * d;
            }
            // The dive: on along it faster, a little lift, then up (if still rising) and down to `rise`.
            double vx = Math.Max(v, Math.Min(v + DiveBoost, DiveMaxSpeed));
            vy += DiveLift / 4;
            double air;
            if (vy > 0)
            {
                double high = y + vy * vy / (2 * RiseGravity);
                if (high < rise) return 0;
                air = vy / RiseGravity + Math.Sqrt(2 * (high - rise) / FallGravity);
            }
            else
            {
                if (y < rise) return 0;
                air = (vy + Math.Sqrt(vy * vy + 2 * FallGravity * (y - rise))) / FallGravity;
            }
            return v * a + vx * air;
        }

        // The king's run (ChessPieces: Move 0.8, the slowest piece that jumps) and how far it carries onto a TowerStep higher
        // top: 2.0 m/s, 1.149 m. Every take-off edge and landing opening is sized so the king makes it from anywhere in it.
        // R928: KingLevelReach, how far it carries onto a level top (1.379 m): the bridge's seams and the scales' level gaps.
        public static double KingRunSpeed => ChessPieces.Stats(PieceKind.King).Move * RunSpeed;

        public static double KingReach => KingRunSpeed * JumpAirSeconds(TowerStep);

        public static double KingLevelReach => KingRunSpeed * JumpAirSeconds(0);

        // ------------------------------------------------------------------ V01 coin stacks (B)

        // Two lanes at x +-TowerLaneX of TowerCount rows of ridged stacks (standing up from KillY1, NoClimb, CourseFloor tops)
        // between the forecourt's edge (TowerFieldZ0) and J1 (TowerFieldZ1), one TowerStep higher per row; J1 is the eighth step.
        // The edge gap along the lane line is TowerGap everywhere; the diameters shrink after the rest (row TowerRest, two stacks
        // at x +-TowerLaneX overlapping 1.1 m, a 3.91 m neck at x 0, CP1), so the last hops are the hardest. The forecourt's
        // take-off edges are open for |x -+ TowerLaneX| <= TowerTakeoffHalf, J1's landings for <= J1LandingHalf: the most off the
        // lane line that the king's reach (KingReach) allows onto row 1 and from row 7, in 0.05 m steps.
        // R928 (v6 2): the lanes at +-3.2 (was 2.2) and every diameter x1.5 ({3.6, 3.4, 3.2, 5.0, 3.0, 2.9, 2.8}); the gap and
        // the step stay, so the hops are v5's and the tops roomier. The openings follow the bigger stacks: TowerTakeoffHalf 0.95
        // -> 1.2 (row 1 Ø5.4: 1.131 m to its round top there, 1.157 m at 1.25, the king's reach 1.149 m), J1LandingHalf 0.85 ->
        // 1.05 (row 7 Ø4.2: 1.131 m, 1.161 m at 1.1).
        public const int TowerCount = 7, TowerRest = 4;
        public const double TowerLaneX = 3.2, TowerGap = 0.85, TowerStep = 0.5, TowerFieldZ0 = ForecourtZ1, TowerFieldZ1 = J1Z0,
                            TowerTakeoffHalf = 1.2, J1LandingHalf = 1.05, TowerBottom = KillY1;
        public static readonly double[] TowerDiameters = { 5.4, 5.1, 4.8, 7.5, 4.5, 4.35, 4.2 };

        // Row k's diameter, k = 1..TowerCount.
        public static double TowerDiameter(int k) => TowerDiameters[k - 1];

        // Row k's centre, k = 1..TowerCount: each row TowerGap past the last's far edge (21.55, 27.65, 33.45, 40.45, 47.3,
        // 52.575, 57.7).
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
        public static double EdgeGapOffLine(int k, double d) => TowerGap + RimSetback(TowerDiameter(k) / 2, d);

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

        // ------------------------------------------------------------------ V14' the gem pendulums (B; R928, v6 2: v5's gold key, three times)

        // GemCount gems hang over the coin field on the middle line x GemPivotX, gem i in the gap after row GemRow[i] (between
        // rows 2-3, 4-5 and 6-7): the pivot (GemPivotX, GemPivotY(i), GemPivotZ(i), the gap's middle), a rigid GemShaft shaft and
        // at its bottom the gem, a grey NoClimb convex solid GemWide[i] across (x) by GemTall[i] (y) and at most GemDeep along z,
        // whose centre hangs GemShaft under the pivot, turned about +z by GemAngle (GemAmplitude sin 2 pi (t + GemPhase[i]) /
        // GemPeriod[i]; positive is Unity's turn about +z, swinging the gem east), across both lanes. GemName is its cut: the
        // ruby a brilliant (a wide crown cone over a pointed pavilion), the emerald a chamfered slab, the diamond an octahedron.
        // The pivot's height puts the gem's centre GemOverTop over the higher row's top (row GemRow[i] + 1, at rest) where it
        // crosses a lane's line. The hit, as v5's key had it: one YardImpact shell GemShellBeyond round the gem, along the swing
        // (alongShare 1), GemPush (at most GemPush) and GemLift up, always a knockdown (GemKnockdown), let through while
        // overlapping - off the stack into the pit, CP0 or CP1. A lamp at each lane's edge on row GemRow[i] (the take-off row;
        // row 6's ride its piston): Stop while the gem is within reach of the lane's line, Go while its next pass is GemGoSeconds
        // and more away, Warn between. Chains, hook and setting are pictures.
        // GemPhase (the Core test "Royal vault gems" prints the windows): the emerald and the diamond swing on the pistons' 4 s;
        // the lanes' pistons and a gem's two sides are both half a cycle apart, so one phase serves both lanes. Each is timed to
        // sweep back over a lane early in that lane's hop window and to stay away to the window's end - "the gem passes, then
        // go": every 4 s each lane has one stretch of 1.27 s (at a run; spec v6 2 asks for 0.8 s and more) in which a run hop
        // both lands (TowerHopOk) and clears the gem (GemHopClear), out of the pistons' own 1.82 and 2.13 s. (Timed to hang over
        // the far lane through the whole window - GemPhase 2.4 and 0.7 - the gems would take nothing from a careful hop.) The
        // ruby swings over fixed rows on its own 3.4 s: a lane is clear for a run hop 1.5 s of every period.
        public const int GemCount = 3;
        public static readonly int[] GemRow = { 2, 4, 6 };
        public static readonly string[] GemName = { "ruby", "emerald", "diamond" };
        public static readonly double[] GemWide = { 1.5, 1.8, 1.5 }, GemTall = { 1.6, 1.3, 1.5 }, GemPeriod = { 3.4, 4.0, 4.0 },
                                        GemPhase = { 0.0, 1.85, 0.0 };
        public const double GemPivotX = 0, GemShaft = 8.0, GemAmplitude = 40, GemOverTop = 0.75, GemDeep = 0.6, GemShellBeyond = 0.1,
                            GemPush = 6, GemLift = 1.5, GemKnockdown = 1.0, GemGoSeconds = 0.9;

        // The gem swinging in the gap after row k, or -1.
        public static int GemAfterRow(int k) => Array.IndexOf(GemRow, k);

        // The pivot's z: the middle of the gap after row GemRow[i] (30.625, 44.625, 55.175).
        public static double GemPivotZ(int i) => TowerFarZ(GemRow[i]) + TowerGap / 2;

        // Degrees from hanging down at which the gem's centre is over a lane's line (23.58).
        public static double GemLaneAngle => Math.Asin(TowerLaneX / GemShaft) * 180 / Math.PI;

        // The pivot's height (9.58, 10.58, 11.58): the gem's centre GemOverTop over the higher row's top at the lane's line.
        public static double GemPivotY(int i) => TowerTop(GemRow[i] + 1) + GemOverTop + GemShaft * Math.Cos(GemLaneAngle * Math.PI / 180);

        // Degrees gem i is turned about +z (the gem east of the pivot for positive).
        public static double GemAngle(int i, double t) =>
            GemAmplitude * Math.Sin(2 * Math.PI * Wrap(t + GemPhase[i], GemPeriod[i]) / GemPeriod[i]);

        // The gem's centre.
        public static double GemX(int i, double t) => GemPivotX + GemShaft * Math.Sin(GemAngle(i, t) * Math.PI / 180);

        public static double GemY(int i, double t) => GemPivotY(i) - GemShaft * Math.Cos(GemAngle(i, t) * Math.PI / 180);

        // Half the gem's width across x, turned with the shaft (its GemWide x GemTall box).
        public static double GemHalfX(int i, double t)
        {
            double a = GemAngle(i, t) * Math.PI / 180;
            return GemWide[i] / 2 * Math.Abs(Math.Cos(a)) + GemTall[i] / 2 * Math.Abs(Math.Sin(a));
        }

        // Whether the gem's shell reaches within BodyHalf of the line x = laneX.
        public static bool GemAtLane(int i, double laneX, double t) =>
            Math.Abs(GemX(i, t) - laneX) < GemHalfX(i, t) + GemShellBeyond + BodyHalf;

        // Seconds until the gem next reaches the lane's line (0.01 s steps; 0 while it is there, a whole period if never).
        public static double GemClearFor(int i, double laneX, double t)
        {
            if (GemAtLane(i, laneX, t)) return 0;
            for (double s = 0.01; s < GemPeriod[i]; s += 0.01) if (GemAtLane(i, laneX, t + s)) return s;
            return GemPeriod[i];
        }

        // The lane lamp on row GemRow[i] (side SideWest or SideEast).
        public static Cue GemCue(int i, int side, double t)
        {
            double clear = GemClearFor(i, side * TowerLaneX, t);
            return clear <= 0 ? Cue.Stop : clear >= GemGoSeconds ? Cue.Go : Cue.Warn;
        }

        // The z band the gem's shell sweeps.
        public static double GemBandZ0(int i) => GemPivotZ(i) - GemDeep / 2 - GemShellBeyond;

        public static double GemBandZ1(int i) => GemPivotZ(i) + GemDeep / 2 + GemShellBeyond;

        // Whether a run hop off row GemRow[i]'s far edge on lane `side` pressed at t at speed v keeps its body (BodyHalf either
        // way of the hips) out of the gem's reach: from its front meeting the band (before the take-off) to its back leaving it,
        // every 0.01 s, the gem stays off the lane.
        public static bool GemHopClear(int i, int side, double t, double v)
        {
            double edge = TowerFarZ(GemRow[i]), lane = side * TowerLaneX;
            double from = (GemBandZ0(i) - BodyHalf - edge) / v, until = (GemBandZ1(i) + BodyHalf - edge) / v;
            for (double s = from; s < until; s += 0.01) if (GemAtLane(i, lane, t + s)) return false;
            return !GemAtLane(i, lane, t + until);
        }

        // Whether a run hop off row k (k = 0 the forecourt .. TowerCount) on lane `side` pressed at t at v lands (TowerHopOk) and,
        // where a gem swings in the gap, clears it (GemHopClear).
        public static bool CoinHopGoes(int k, int side, double t, double v)
        {
            int gem = GemAfterRow(k);
            return TowerHopOk(k, side, t, v) && (gem < 0 || GemHopClear(gem, side, t, v));
        }

        // ------------------------------------------------------------------ the bridge's turning coins (D; R928, v6 3; R929)

        // BridgeCoinCount coins "RV bridge coin 1..3" carry the way from J1 to the climb landing: BridgeCoinDiameter round,
        // BridgeCoinThick thick, tops at Gallery, centres on x BridgeCoinX at BridgeCoinZ(i), their rims BridgeSeam apart - from
        // J1's edge, from each other and from the landing. Each is a VaultMover turning about +y by BridgeCoinAngle (positive is
        // Unity's turn about +y: +z toward +x). CourseFloor, NoClimb, no rails; a fall is the pit's, CP2. J1's north edge and the
        // landing's south edge are open only for |x - BridgeCoinX| <= BridgeCrossHalf. A seam is a hop: BridgeSeam on the middle
        // line, wider off it between the round rims - at most BridgeHopMax within BridgeHopHalf of the line (under the king's
        // level jump, KingLevelReach). A gear and a pillar under each coin and the chains between them are pictures.
        // R929 (the user, 2026-11-29: "발판을 '금화' 모형으로 만들어야 하고 현재 그 발판과 망치의 회전 속도가 너무 느리니까 더 빠르게
        // 만들어줘. 또한 발판이 돌아가다 랜덤한 타이밍에 멈추고, 이후 다시 원래방향 or 반대방향으로 회전하도록 만들어줘"): each coin
        // runs a schedule of fixed slots BridgeSlot[i] long (slot n is BridgeSlotIndex, counted from BridgeSlotPhase[i]), each
        // slot one spin and one stop, drawn from a fixed integer hash of n (BridgeSlotTurn). R929b: the three coins share their
        // slots - one hash of n alone draws the spin's length (one of BridgeMoves, at a coin's own speed between its ramps) and
        // whether the spin or the stop comes first (even odds) - so they all stop at the same random moment, BridgeStopMin..
        // BridgeStopMax s, and set off together; each coin's own hash of n draws the way it then turns (even odds). A coin turns
        // a whole number of eighth turns (BridgeStep) in its spin, the nearest to its cruise speed BridgeCoinSpeed[i] (36, 48 and
        // 60 deg/s: rims 2.83, 3.77 and 4.71 m/s; v6's 12, 18 and 26 x 2.3 to 3) and always more than the slower coin's
        // (BridgeEighths: 30 / 45 / 60 deg/s on a 3 s move, 36 / 48 / 60 on a 3.75 s one), with BridgeRamp ramps
        // (SortingYardRules.Profile: the speed, and with it the carry, never jumps). Why shared: three coins stopping on their
        // own left a careful crosser two calm rims at a seam so seldom that the bridge took a minute (the bot probe, R929). The angle counts from 0 at each
        // slot's start, so every slot ends at rest on a multiple of 45 deg: the builder makes each coin's look and collider
        // repeat every 45 deg, and the mover treats a change of slot as a cut (BridgeCoinCut: the pose jumps by whole eighths,
        // which shows nothing, and no rider is told it moved). Two slots in a row can join two stops (up to 2 BridgeStopMax
        // still) or two spins (at rest only for the instant between, the second maybe the other way). The coin's lamps
        // (BridgeCoinCue): Go while still, Warn in the last BridgeWarnSeconds before it turns, Stop while it turns.
        public const int BridgeCoinCount = 3;
        public const double BridgeCoinX = 0, BridgeCoinDiameter = 9, BridgeCoinThick = 1, BridgeSeam = 0.3, BridgeCrossHalf = 2.5,
                            BridgeHopHalf = 2, BridgeHopMax = 1.3;
        // Cruise speeds (deg/s, magnitudes: the way comes from the slot), the slots' length and offset on the clock (the same for
        // every coin; the offset off any whole millisecond, so no slot edge sits on a stepped clock's tick), and a spin's seconds at its speed between its ramps (BridgeMoves; the ramp adds BridgeRamp): stops of 3.7
        // or 2.95 s (BridgeStopMax, BridgeStopMin), the coins still about 48 % of the time - all together. R929b: 7 s slots (were
        // 6.3): with 6.3 s the bots' bridge beat took about 38 s, waiting for a stop and a hammer's clear window at once; 7 s
        // brought it to 28.5-32.1 s.
        public static readonly double[] BridgeCoinSpeed = { 36, 48, 60 }, BridgeSlot = { 7.0, 7.0, 7.0 }, BridgeSlotPhase = { 0.3705, 0.3705, 0.3705 },
                                        BridgeMoves = { 3.0, 3.75 };
        public const double BridgeStep = 45, BridgeRamp = 0.3, BridgeStopMin = 2.95, BridgeStopMax = 3.7, BridgeWarnSeconds = 0.6;
        // The careful model's calm (CarefulRunSeconds): a coin's rim at most this fast through a hop onto it. A rim always under
        // the asked speed is calm for BridgeAlwaysCalm seconds.
        public const double BridgeCalmRim = 1.0, BridgeAlwaysCalm = 1e6;
        public const ulong BridgeSalt = 0x52564243UL;   // "RVBC"

        // Coin i's centre (71.45, 80.75, 90.05), and the middle of the seam after it (i = 0, 1: 76.1, 85.4).
        public static double BridgeCoinZ(int i) => BridgeZ0 + BridgeSeam + BridgeCoinDiameter / 2 + i * (BridgeCoinDiameter + BridgeSeam);

        public static double BridgeSeamZ(int i) => BridgeCoinZ(i) + (BridgeCoinDiameter + BridgeSeam) / 2;

        // What a hop over a seam or an edge walks: the gap and a body's length (0.9 m).
        public const double BridgeHopLong = BridgeSeam + 2 * BodyHalf;

        // One slot's turn: the way (+1 Unity's turn about +y, -1 the other), whether the spin comes first, its eighth turns, its
        // speed between the ramps (deg/s), the spin's seconds (ramps in), where in the slot it starts, and the stop's seconds.
        public struct BridgeTurn
        {
            public int Direction, Eighths;
            public bool SpinFirst;
            public double Speed, Spin, Start, Stop;
        }

        // Coin i's eighth turns in a spin of `move` seconds between its ramps: the nearest to its cruise speed, and more than the
        // slower coin's, so the three always turn at three speeds (2 / 3 / 4 on a 3 s move, 3 / 4 / 5 on a 3.75 s one).
        public static int BridgeEighths(int i, double move)
        {
            int k = Math.Max(1, (int)Math.Round(BridgeCoinSpeed[i] * move / BridgeStep));
            return i > 0 ? Math.Max(k, BridgeEighths(i - 1, move) + 1) : k;
        }

        // The fewest and the most eighth turns coin i's spins take.
        public static int BridgeEighthsMin(int i) => BridgeEighths(i, BridgeMoves[0]);

        public static int BridgeEighthsMax(int i) => BridgeEighths(i, BridgeMoves[BridgeMoves.Length - 1]);

        // Slot n of coin i: its length and order shared by all three coins, its way the coin's own.
        public static BridgeTurn BridgeSlotTurn(int i, long n)
        {
            ulong shared = VaultHash(BridgeSalt, BridgeCoinCount, n), own = VaultHash(BridgeSalt, i, n);
            double move = BridgeMoves[(int)((shared >> 8) % (ulong)BridgeMoves.Length)];
            int k = BridgeEighths(i, move);
            double spin = move + BridgeRamp, stop = BridgeSlot[i] - spin;
            bool first = (shared & 2) != 0;
            return new BridgeTurn
            {
                Direction = (own & 1) != 0 ? 1 : -1, Eighths = k, SpinFirst = first, Speed = k * BridgeStep / move, Spin = spin, Start = first ? 0 : stop, Stop = stop
            };
        }

        // Seconds into coin i's slot at t, and the slot's number (taken from the wrapped time, as BoardPatternAt does, so the two
        // agree at a slot's very edge on a Unix-scale clock too).
        static double BridgeU(int i, double t, out long n)
        {
            double s = t + BridgeSlotPhase[i], u = Wrap(s, BridgeSlot[i]);
            n = (long)Math.Round((s - u) / BridgeSlot[i]);
            return u;
        }

        public static long BridgeSlotIndex(int i, double t)
        {
            BridgeU(i, t, out long n);
            return n;
        }

        public static double BridgeSlotTime(int i, double t) => BridgeU(i, t, out _);

        // Whether coin i's pose from one clock time to another is a cut (a new slot, the angle back from a multiple of 45 to 0),
        // not a motion: what VaultMover's cuts are given.
        public static bool BridgeCoinCut(int i, double from, double to) => BridgeSlotIndex(i, from) != BridgeSlotIndex(i, to);

        // Degrees coin i is turned about +y, 0..360 (360 itself never: a hair under 0 wraps to 0): from 0 at its slot's start, by
        // the slot's spin.
        public static double BridgeCoinAngle(int i, double t)
        {
            double u = BridgeU(i, t, out long n);
            var turn = BridgeSlotTurn(i, n);
            double a = Wrap(turn.Direction * BridgeStep * turn.Eighths * SortingYardRules.Profile(u - turn.Start, turn.Spin, BridgeRamp), 360);
            return a < 360 ? a : 0;
        }

        // How fast it turns, deg/s about +y (the angle's rate; positive is Unity's turn about +y).
        public static double BridgeCoinOmega(int i, double t)
        {
            double u = BridgeU(i, t, out long n);
            var turn = BridgeSlotTurn(i, n);
            return turn.Direction * BridgeStep * turn.Eighths * ProfileRate(u - turn.Start, turn.Spin, BridgeRamp);
        }

        // The speed of coin i's rim at its cruise, and at t, m/s.
        public static double BridgeCoinRimSpeed(int i) => BridgeCoinSpeed[i] * Math.PI / 180 * BridgeCoinDiameter / 2;

        public static double BridgeCoinRimSpeed(int i, double t) => Math.Abs(BridgeCoinOmega(i, t)) * Math.PI / 180 * BridgeCoinDiameter / 2;

        // Whether coin i is at rest (in its slot's stop).
        public static bool BridgeCoinStill(int i, double t)
        {
            double u = BridgeU(i, t, out long n);
            var turn = BridgeSlotTurn(i, n);
            return turn.SpinFirst ? u >= turn.Spin : u < turn.Start;
        }

        // Seconds until coin i next starts turning (while it turns: the spin after this one, which may follow at once).
        public static double BridgeCoinTurnsIn(int i, double t)
        {
            double u = BridgeU(i, t, out long n);
            var turn = BridgeSlotTurn(i, n);
            if (!turn.SpinFirst && u < turn.Start) return turn.Start - u;
            return BridgeSlot[i] - u + BridgeSlotTurn(i, n + 1).Start;
        }

        // Seconds coin i stays still from t (0 while it turns).
        public static double BridgeCoinStillFor(int i, double t) => BridgeCoinStill(i, t) ? BridgeCoinTurnsIn(i, t) : 0;

        // The coin's lamps: Go while still, Warn in the last BridgeWarnSeconds before it turns, Stop while it turns.
        public static Cue BridgeCoinCue(int i, double t) =>
            !BridgeCoinStill(i, t) ? Cue.Stop : BridgeCoinTurnsIn(i, t) <= BridgeWarnSeconds ? Cue.Warn : Cue.Go;

        // Seconds from t through which coin i's rim stays at most maxRim m/s (0 while it is faster; BridgeAlwaysCalm when no spin
        // of the next few slots is faster). In a spin the rim passes maxRim a share maxRim / the spin's rim into the ramp up and
        // as far before the ramp down's end.
        public static double BridgeCoinCalmFor(int i, double t, double maxRim)
        {
            double u = BridgeU(i, t, out long n), calm = 0;
            for (int s = 0; s < 4; s++, u = 0)
            {
                var turn = BridgeSlotTurn(i, n + s);
                double q = maxRim / (turn.Speed * Math.PI / 180 * BridgeCoinDiameter / 2);
                if (q < 1)
                {
                    double ramp = Math.Max(0, q) * BridgeRamp, fast = turn.Start + ramp, slow = turn.Start + turn.Spin - ramp;
                    if (u > fast && u < slow) return calm;
                    if (u <= fast) return calm + fast - u;
                }
                calm += BridgeSlot[i] - u;
            }
            return BridgeAlwaysCalm;
        }

        // The same for both coins at seam s (0: coins 1 and 2, 1: coins 2 and 3): for the bots to time a seam's hop.
        public static double BridgeSeamCalmFor(int seam, double t, double maxRim) =>
            Math.Min(BridgeCoinCalmFor(seam, t, maxRim), BridgeCoinCalmFor(seam + 1, t, maxRim));

        // The coin whose top holds (x, z), or -1.
        public static int BridgeCoinAt(double x, double z)
        {
            double r = BridgeCoinDiameter / 2;
            for (int i = 0; i < BridgeCoinCount; i++)
                if ((x - BridgeCoinX) * (x - BridgeCoinX) + (z - BridgeCoinZ(i)) * (z - BridgeCoinZ(i)) <= r * r) return i;
            return -1;
        }

        // How fast coin i carries a rider standing at (x, z) at t, m/s along x and along z (what a rider holds against).
        public static double BridgeCoinCarryX(int i, double x, double z, double t) => BridgeCoinOmega(i, t) * Math.PI / 180 * (z - BridgeCoinZ(i));

        public static double BridgeCoinCarryZ(int i, double x, double z, double t) => -BridgeCoinOmega(i, t) * Math.PI / 180 * (x - BridgeCoinX);

        // The gap between two neighbouring coins' rims, and between a coin's rim and a straight edge (J1's, the landing's), x
        // metres off the middle line.
        public static double BridgeSeamGap(double x) => BridgeSeam + 2 * RimSetback(BridgeCoinDiameter / 2, x);

        public static double BridgeEdgeGap(double x) => BridgeSeam + RimSetback(BridgeCoinDiameter / 2, x);

        // ------------------------------------------------------------------ V04 dial hammers (D)

        // Two Spinners turning about +x over the bridge, axles HammerAxleAbove over it at HammerAxleX, in the same phase (D4: the
        // art's pair; R725's half-turn pair let sprinters chain 94 %): nobody chains both in one clear window (it takes 5.1 m/s),
        // everyone stops once in the rest cell between their zones. Angle 0 is the head hanging down; positive turns sweep -z at
        // the bottom. R927 (v5 3.4, the v4 "hammer knock-off"): the hit throws the pawn off the way rather than back along it:
        // each hammer's one shell pushes mostly sideways, away from the head's middle line (x = HammerAxleX) - HammerAlongShare
        // along the sweep, the knockback HammerSidePush (at most HammerSidePush), HammerLift up, always a knockdown
        // (HammerKnockdown) - and the bridge has no rails, so a hit ends in the pit and respawns at CP2.
        // R928 (v6 3): the axles stand over the bridge's two seams (HammerAxleZ = BridgeSeamZ: 76.1, 85.4; were 65.5, 77.5 over a
        // walkway), the head hanging down in the seam's crossing, wider than it (HammerAcross / 2 >= BridgeCrossHalf +
        // BodyHalf). A zone reaches HammerZoneHalf either way of its axle, over the two coins' near parts; the rest cell between
        // the zones is the middle 2.34 m of coin 2, which turns. The floor turns, so the warning is on lamps by each axle's
        // posts (HammerCue), not on a floor patch.
        // R929 (the user's "망치의 회전 속도가 너무 느리니까 더 빠르게"): 76 deg/s (was 60) - a turn 4.74 s, the head at body height
        // 1.53 s of it and clear 3.20 s (HammerClearWindow): the fastest whole degree a second in which a walker at RunSpeed
        // passes the head's reach and its own body (HammerPassLong, 6.75 m: 2.70 s) inside one clear window with 0.25 s to spare
        // at each end (a whole zone, the reach and its margin, 2.78 s: 0.21 s). The king at its run (2.0 m/s, 3.38 s) cannot; it
        // sprints through (2.88 m/s, 2.34 s).
        public static readonly double[] HammerAxleZ = { 76.1, 85.4 };
        public const double HammerAxleX = BridgeCoinX, HammerDegreesPerSecond = 76, HammerPairSeconds = 0, HammerAxleAbove = 4.4,
                            HammerInner = 2.9, HammerOuter = 4.3, HammerAlong = 2.2, HammerAcross = 6.4, HammerBodyTop = 1.2,
                            HammerBodyMargin = 0.4, HammerKnockdown = 1.0, HammerSidePush = 5.5, HammerAlongShare = 0.25, HammerLift = 1.0;

        public static double HammerPhase(int i) => i * HammerPairSeconds;   // the same phase

        public static double HammerAngle(int i, double t) => Wrap(HammerDegreesPerSecond * (t + HammerPhase(i)), 360);

        // The head's outer corner, from the axle.
        static double Corner => Math.Sqrt(HammerOuter * HammerOuter + HammerAlong * HammerAlong / 4);

        // Half the arc (degrees either side of hanging down) through which part of the head is below HammerBodyTop.
        public static double HammerBodyHalfAngle =>
            (Math.Acos((HammerAxleAbove - HammerBodyTop) / Corner) + Math.Atan2(HammerAlong / 2, HammerOuter)) * 180 / Math.PI;   // 58.22

        // Half the length of the way the head sweeps at body height, plus a margin.
        public static double HammerZoneHalf => Math.Sqrt(Corner * Corner - Math.Pow(HammerAxleAbove - HammerBodyTop, 2)) + HammerBodyMargin;   // 3.48

        // R929: the seconds a turn in which the head is clear of body height (3.20), and the way a body walks from meeting the
        // head's reach to leaving it - the reach either side of the axle and the body's length (6.75 m).
        public static double HammerClearWindow => (360 - 2 * HammerBodyHalfAngle) / HammerDegreesPerSecond;

        public static double HammerPassLong => 2 * (HammerZoneHalf - HammerBodyMargin) + 2 * BodyHalf;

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

        // ------------------------------------------------------------------ V13 the climb face (E; R929: 7 x 5 drawers)

        // The vault's one climbable face (D2, D3): the vault block's south face over the landing, x FaceX0..FaceX1, y
        // FaceFoot..FaceTop. R929 (the user, 2026-11-29: "서랍장 벽이 3열 중에 2열에 있는 칸들밖에 안 튀어나와. 모든 칸이 랜덤하게
        // 튀어나오도록 바꿔. 그리고 3열만 만드니까 너무 낮고 쉽게 클리어 하는데 세로로 총 7열(7칸)로 만든 상태로 재구성해줘"): the face
        // is a chest of drawers ClimbRows rows of ClimbCellTall by ClimbFiles files of ClimbFileWide - row r (0 at the foot)
        // ClimbCellY0(r)..ClimbCellY1(r), file f (0 west) ClimbFileX(f) and half a file either way - and every cell a drawer:
        // its front ("Climb ..." part, climbable, ClimbPlate thick, its face at ClimbFaceFrontZ when in and ClimbDrawerTravel
        // nearer the landing when out) rides its own VaultMover root with a NoClimb body ClimbDrawerBodyDeep deep behind it (no
        // floor on it, too shallow to top out on), in front of the block's NoClimb body. No fixed plates. Each cell punches once
        // in every ClimbCellSlot seconds of its own slots (offset ClimbCellPhase), at a time drawn inside the slot from a fixed
        // integer hash of the cell and the slot's number (ClimbCellPunchAt): a warning ClimbWarnSeconds long, then out
        // (ClimbOut), hold (ClimbHold) and back in (ClimbIn), all inside the slot. The hit (a VaultDrawerPunch reaching
        // ClimbPunchReach in front of the front) is live only while punching out (ClimbCellPunching): it pushes ClimbPunchPush
        // toward -z and ClimbPunchLift up, no knockdown, and a climber lets go and drops onto the landing - off the top two rows
        // perhaps from over 4.13 m, onto a knockdown. The drawer's own rim (ClimbCellCue): Warn in the warning, Stop out or
        // moving, Off at rest. The file lamps at ClimbLampY over the face (ClimbFileCue): Go while a pawn latching now at the
        // file's foot would climb clear of every punch (ClimbPathClear at ClimbUpSpeed, ClimbSafeMargin either side) and still
        // would ClimbFileWarnSeconds on, Warn in that last part, Stop otherwise.
        // The numbers: the rook (the slowest climber) climbs the 5.6 m on 83 % of its stamina; with a 20 s slot a pawn latching
        // at a random time on one file is punched in about two climbs of five (the Core test "Royal vault climb" prints it), and
        // a careful one finds a clear start on one of the five files in well under a second.
        public const double FaceZ = LandingZ1, FaceX0 = ApronX0, FaceX1 = ApronX1, FaceFoot = Gallery, ClimbPlate = 0.2;
        public const double ClimbFaceFrontZ = FaceZ - ClimbPlate;   // 100.65
        public const int ClimbFiles = 5, ClimbRows = 7, ClimbCellTallCm = 80;
        // A cell's height (0.8) and the face's top (9.6, the roof): counted in centimetres, so that every row's edge is the double
        // nearest its decimal (4.8, 5.6 .. 9.6; 4 + 7 x 0.8 is 9.600000000000001).
        public const double ClimbCellTall = ClimbCellTallCm / 100.0, FaceTop = (FaceFoot * 100 + ClimbRows * ClimbCellTallCm) / 100.0;
        public const double ClimbFileWide = 2.0, ClimbDrawerTravel = 0.35, ClimbDrawerBodyDeep = 0.6, ClimbOut = 0.3, ClimbHold = 0.6,
                            ClimbIn = 0.6, ClimbPunchPush = 2.5, ClimbPunchLift = 0.5, ClimbPunchReach = 0.25, ClimbWarnSeconds = 1.0,
                            ClimbCellSlot = 20, ClimbSafeMargin = 0.25, ClimbFileWarnSeconds = 0.5, ClimbLampY = FaceTop + 0.1;
        // Out, hold and in (1.5 s; summed so that it is the double 1.5).
        public const double ClimbAway = ClimbHold + ClimbIn + ClimbOut;
        public const ulong ClimbSalt = 0x5256434CUL, ClimbPhaseSalt = 0x52564350UL;   // "RVCL", "RVCP"
        // Where a climber's hips stand at the face's foot (P16), 0.2 m in front of the fronts, and the height at which the face's
        // span is probed (the bottom row's middle).
        public const double ClimbStandZ = ClimbFaceFrontZ - 0.2, ClimbProbeY = FaceFoot + ClimbCellTall / 2;   // 100.45, 4.4

        // File f's middle, and the file a climber at x is in (-1 off the face).
        public static double ClimbFileX(int f) => FaceX0 + ClimbFileWide * (f + 0.5);

        public static int ClimbFileAt(double x) => x < FaceX0 || x > FaceX1 ? -1 : Math.Min(ClimbFiles - 1, (int)Math.Floor((x - FaceX0) / ClimbFileWide));

        // Row r's bottom and top (r = 0..ClimbRows; ClimbCellY0(ClimbRows) is FaceTop), and the row at height y (-1 off the face).
        public static double ClimbCellY0(int r) => (FaceFoot * 100 + r * ClimbCellTallCm) / 100.0;

        public static double ClimbCellY1(int r) => ClimbCellY0(r + 1);

        public static int ClimbRowAt(double y)
        {
            if (y < FaceFoot || y > FaceTop) return -1;
            for (int r = 0; r < ClimbRows - 1; r++) if (y < ClimbCellY1(r)) return r;
            return ClimbRows - 1;
        }

        static int ClimbCell(int f, int r) => f * ClimbRows + r;

        // Where cell (f, r)'s slots start: its own offset on the clock, 0..ClimbCellSlot, from the hash (so the 35 cells never
        // share a lull at their slots' edges).
        public static double ClimbCellPhase(int f, int r) => ClimbCellSlot * Unit(VaultHash(ClimbPhaseSalt, ClimbCell(f, r), 0));

        // Seconds into cell (f, r)'s slot at t, and the slot's number (from the wrapped time, as BoardPatternAt).
        static double ClimbU(int f, int r, double t, out long n)
        {
            double s = t + ClimbCellPhase(f, r), u = Wrap(s, ClimbCellSlot);
            n = (long)Math.Round((s - u) / ClimbCellSlot);
            return u;
        }

        public static long ClimbCellSlotIndex(int f, int r, double t)
        {
            ClimbU(f, r, t, out long n);
            return n;
        }

        public static double ClimbCellSlotTime(int f, int r, double t) => ClimbU(f, r, t, out _);

        // Seconds into slot n at which cell (f, r)'s punch starts: ClimbWarnSeconds .. ClimbCellSlot - ClimbAway, so that its
        // warning and its whole stroke lie inside the slot.
        public static double ClimbCellPunchAt(int f, int r, long n) =>
            ClimbWarnSeconds + (ClimbCellSlot - ClimbWarnSeconds - ClimbAway) * Unit(VaultHash(ClimbSalt, ClimbCell(f, r), n));

        // 0 in .. 1 out (smoothstep strokes; the front's peak 0.35 x 1.5 / 0.3 = 1.75 m/s).
        public static double ClimbCellOut(int f, int r, double t)
        {
            double u = ClimbU(f, r, t, out long n), p = ClimbCellPunchAt(f, r, n);
            if (u < p) return 0;
            u -= p;
            if (u < ClimbOut) return Smooth(u / ClimbOut);
            u -= ClimbOut;
            if (u < ClimbHold) return 1;
            u -= ClimbHold;
            return u < ClimbIn ? 1 - Smooth(u / ClimbIn) : 0;
        }

        // The z of the drawer front's outer (-z) face: ClimbFaceFrontZ in, ClimbDrawerTravel nearer the landing out.
        public static double ClimbCellFrontZ(int f, int r, double t) => ClimbFaceFrontZ - ClimbDrawerTravel * ClimbCellOut(f, r, t);

        // Whether the drawer is punching out (the only time its hit is live), in its warning, or out or moving.
        public static bool ClimbCellPunching(int f, int r, double t)
        {
            double u = ClimbU(f, r, t, out long n), p = ClimbCellPunchAt(f, r, n);
            return u >= p && u < p + ClimbOut;
        }

        public static bool ClimbCellWarn(int f, int r, double t)
        {
            double u = ClimbU(f, r, t, out long n), p = ClimbCellPunchAt(f, r, n);
            return u >= p - ClimbWarnSeconds && u < p;
        }

        public static bool ClimbCellAway(int f, int r, double t)
        {
            double u = ClimbU(f, r, t, out long n), p = ClimbCellPunchAt(f, r, n);
            return u >= p && u < p + ClimbAway;
        }

        // Seconds until the drawer next starts punching out (0 while it punches).
        public static double ClimbCellPunchIn(int f, int r, double t)
        {
            double u = ClimbU(f, r, t, out long n), p = ClimbCellPunchAt(f, r, n);
            if (u < p) return p - u;
            return u < p + ClimbOut ? 0 : ClimbCellSlot - u + ClimbCellPunchAt(f, r, n + 1);
        }

        // The drawer's rim: Warn in the warning, Stop out or moving, Off at rest.
        public static Cue ClimbCellCue(int f, int r, double t) =>
            ClimbCellWarn(f, r, t) ? Cue.Warn : ClimbCellAway(f, r, t) ? Cue.Stop : Cue.Off;

        // The pawn's climb (RagdollTuning: climbSpeed 1.2 m/s, climbTopOut 0.45 s, climbStaminaMax 8 s drained at 1 a second
        // while climbing, nothing in the top-out), times a piece's Climb (ChessPieces: the rook's 0.7). A climber is modelled as
        // a ClimbBodyTall body whose bottom starts at the face's foot as it latches and rises at its climb speed to the top.
        public const double ClimbUpSpeed = 1.2, ClimbTopOut = 0.45, StaminaSeconds = 8, ClimbBodyTall = 1.0;

        // Seconds from latching at the foot to standing on top of h metres of face: a pawn 5.6 m in 4.67 + 0.45 = 5.12 s, a rook
        // 6.67 + 0.45 s.
        public static double ClimbSeconds(double h, double scale) => h / (ClimbUpSpeed * scale) + ClimbTopOut;

        // The share of a full stamina bar that h metres of climbing spend: a pawn 5.6 m 58 %, a rook 83 %.
        public static double ClimbStaminaShare(double h, double scale) => h / (ClimbUpSpeed * scale) / StaminaSeconds;

        // Seconds after latching at the foot that a climber's body (at climbSpeed) starts and stops overlapping row r.
        public static double ClimbRowEnters(int r, double climbSpeed) => Math.Max(0, ClimbCellY0(r) - ClimbBodyTall - FaceFoot) / climbSpeed;

        public static double ClimbRowLeaves(int r, double climbSpeed) => (ClimbCellY1(r) - FaceFoot) / climbSpeed;

        // A punch of row r's drawer starting p seconds after t meets a climb up the file started w seconds after t at climbSpeed
        // when its out stroke, margin wider either side, meets the time the body overlaps the row: for starts w strictly
        // between p - margin - leaves and p + ClimbOut + margin - enters. The latest end of such a span over every row's
        // drawers that holds w, or -1 if none does. Counted from t's slot, so a Unix-scale clock loses nothing.
        static double ClimbBlockedUntil(int f, double t, double w, double climbSpeed, double margin)
        {
            double until = -1;
            for (int r = 0; r < ClimbRows; r++)
            {
                double enters = ClimbRowEnters(r, climbSpeed), leaves = ClimbRowLeaves(r, climbSpeed), u = ClimbU(f, r, t, out long n);
                long j0 = (long)Math.Floor((w + enters - ClimbOut - margin + u) / ClimbCellSlot), j1 = (long)Math.Floor((w + leaves + margin + u) / ClimbCellSlot);
                for (long j = j0; j <= j1; j++)
                {
                    double p = j * ClimbCellSlot - u + ClimbCellPunchAt(f, r, n + j), lo = p - margin - leaves, hi = p + ClimbOut + margin - enters;
                    if (lo < w && w < hi) until = Math.Max(until, hi);
                }
            }
            return until;
        }

        // Whether a climb up file f latched at t at climbSpeed meets no punching drawer its body overlaps, margin seconds either
        // side of each out stroke.
        public static bool ClimbPathClear(int f, double t, double climbSpeed, double margin) => ClimbBlockedUntil(f, t, 0, climbSpeed, margin) < 0;

        // Seconds from t until such a climb could start (0 if it can now).
        public static double ClimbClearIn(int f, double t, double climbSpeed, double margin)
        {
            double w = 0;
            for (int n = 0; n < 10000; n++)
            {
                double until = ClimbBlockedUntil(f, t, w, climbSpeed, margin);
                if (until < 0) return w;
                w = until;
            }
            return w;
        }

        // Seconds from t through which such a climb could still start (0 if it cannot now; ClimbCellSlot at the most).
        public static double ClimbClearFor(int f, double t, double climbSpeed, double margin)
        {
            if (!ClimbPathClear(f, t, climbSpeed, margin)) return 0;
            double first = ClimbCellSlot;
            for (int r = 0; r < ClimbRows; r++)
            {
                double enters = ClimbRowEnters(r, climbSpeed), leaves = ClimbRowLeaves(r, climbSpeed), u = ClimbU(f, r, t, out long n);
                long j0 = (long)Math.Floor((margin + leaves + u) / ClimbCellSlot), j1 = (long)Math.Floor((ClimbCellSlot + margin + leaves + u) / ClimbCellSlot);
                for (long j = j0; j <= j1; j++)
                {
                    double lo = j * ClimbCellSlot - u + ClimbCellPunchAt(f, r, n + j) - margin - leaves;
                    if (lo >= 0) first = Math.Min(first, lo);
                }
            }
            return first;
        }

        // File f's lamp over the face, judged for a pawn: Go while every climb latched from now to ClimbFileWarnSeconds on would
        // meet no punch (ClimbSafeMargin either side), Warn in that last part, Stop while one latched now would.
        public static Cue ClimbFileCue(int f, double t)
        {
            double clear = ClimbClearFor(f, t, ClimbUpSpeed, ClimbSafeMargin);
            return clear <= 0 ? Cue.Stop : clear >= ClimbFileWarnSeconds ? Cue.Go : Cue.Warn;
        }

        // ------------------------------------------------------------------ the roof gauntlet's cells (F; R928, v6 4)

        // From GauntletZ0 the walk is RoofCellCount cells RoofCellLong long with RoofJoint joints before, between and after them
        // (the first joint from the apron, the last to the walk's open north edge RoofZ1). A joint is railed on both sides. A
        // cell has its device on the side RoofCellSide[c] - a drawer's cabinet (V08) or, where RoofCellWind[c], a wind jet's wall
        // (V21) - and on the other side an open edge over the pit, toward which the device throws (a fall respawns at CP4):
        //   D1 104..107 cabinet west   W1 108..111 jet east   D2 112..115 cabinet east   W2 116..119 jet west   D3 120..123 cabinet west
        public const int RoofCellCount = 5;
        public const double GauntletZ0 = 104, RoofCellLong = 3, RoofJoint = 1;
        public static readonly int[] RoofCellSide = { SideWest, SideEast, SideEast, SideWest, SideWest };
        public static readonly bool[] RoofCellWind = { false, true, false, true, false };

        public enum RoofEdge { Rail, Cabinet, Jet, Open }

        // Cell c's south and north ends.
        public static double RoofCellZ0(int c) => GauntletZ0 + c * (RoofCellLong + RoofJoint);

        public static double RoofCellZ1(int c) => RoofCellZ0(c) + RoofCellLong;

        // The cell holding z, or -1 (the apron, a joint, past the walk).
        public static int RoofCellAt(double z)
        {
            for (int c = 0; c < RoofCellCount; c++) if (z >= RoofCellZ0(c) && z <= RoofCellZ1(c)) return c;
            return -1;
        }

        // What stands on the walk's edge on `side` (SideWest or SideEast) at z (ApronZ1..RoofZ1).
        public static RoofEdge RoofEdgeAt(double z, int side)
        {
            int c = RoofCellAt(z);
            if (c < 0) return RoofEdge.Rail;
            return side != RoofCellSide[c] ? RoofEdge.Open : RoofCellWind[c] ? RoofEdge.Jet : RoofEdge.Cabinet;
        }

        // ------------------------------------------------------------------ V08 roof drawers (F)

        // Three drawers sweep the walk's full width out of cabinets beside it, drawer i in cell DrawerCell[i] out of the cabinet
        // on side DrawerSide[i]: the face is at the walk's edge on that side when in, at the far edge (the cell's open edge,
        // over the pit, never past it) when out. Nobody passes all three without stopping in a joint. A sweep knocks down and
        // carries the body off the open edge into the pit; it respawns at CP4, on the apron.
        // R928 (v6 4): drawers from both sides (west, east, west; v5's three came out of one cabinet over a 4 m ledge), DrawerLong
        // 2.4 -> 2.6 in the 3 m cells, the travel the walk's 6 m, out and back 1.0 -> 1.4 s (the face still under 5.3 m/s), the
        // cycle 4.8 -> 5.6 s, DrawerPhase {0, 1.6, 3.2} -> {0, 1.9, 3.7}. A cabinet is CabinetDeep deep (x 3..9.5 or -9.5..-3)
        // and CabinetTall tall, on piers; lamps by each drawer as before.
        public static readonly double[] DrawerZ = { 105.5, 113.5, 121.5 }, DrawerPhase = { 0.0, 1.9, 3.7 };
        public static readonly int[] DrawerSide = { SideWest, SideEast, SideWest }, DrawerCell = { 0, 2, 4 };
        public const double DrawerLong = 2.6, DrawerTravel = RoofWalkX1 - RoofWalkX0, DrawerRest = 2.4, DrawerOutSeconds = 1.4, DrawerHold = 0.4,
                            DrawerInSeconds = 1.4, DrawerRamp = 0.25, DrawerWarnSeconds = 1.0, CabinetDeep = 6.5, CabinetTall = 3.5;
        public static double DrawerCycle => DrawerRest + DrawerOutSeconds + DrawerHold + DrawerInSeconds;   // 5.6

        // R725 fun pass: how long a drawer's knockdown keeps the pawn down (the builder's YardImpact knockdownSeconds, a face
        // coming at over 3 m/s). The sweep throws them off the walk into the pit.
        public const double DrawerKnockdown = 1.8;

        // R725 review: the drawer's hit (the builder's YardImpact shell round the drawer) starts DrawerShellBeyond ahead of the
        // face, so DrawerBlocked and DrawerClearFor time a body against that reach (DrawerReachX), not the face.
        public const double DrawerShellBeyond = 0.3;

        static double DU(int i, double t) => Wrap(t + DrawerPhase[i], DrawerCycle);

        // 0 in the cabinet .. 1 out across the walk.
        public static double DrawerOut(int i, double t)
        {
            double u = DU(i, t);
            if (u < DrawerRest) return 0;
            u -= DrawerRest;
            if (u < DrawerOutSeconds) return SortingYardRules.Profile(u, DrawerOutSeconds, DrawerRamp);
            u -= DrawerOutSeconds;
            if (u < DrawerHold) return 1;
            u -= DrawerHold;
            return 1 - SortingYardRules.Profile(u, DrawerInSeconds, DrawerRamp);   // face peak 6 / 1.15 = 5.22 m/s
        }

        // The face's x: the walk's edge on the cabinet's side when in, the far edge when out.
        public static double DrawerFaceX(int i, double t) => RoofWalkX + DrawerSide[i] * (RoofWalkHalf - DrawerTravel * DrawerOut(i, t));

        // How far across the drawer's hit reaches: its shell's face, DrawerShellBeyond ahead of the drawer's.
        public static double DrawerReachX(int i, double t) => DrawerFaceX(i, t) - DrawerSide[i] * DrawerShellBeyond;

        // The last DrawerWarnSeconds of the rest.
        public static bool DrawerWarn(int i, double t)
        {
            double u = DU(i, t);
            return u >= DrawerRest - DrawerWarnSeconds && u < DrawerRest;
        }

        // Whether the drawer's reach has come to a body at x (BodyHalf either way of its middle).
        public static bool DrawerBlocked(int i, double x, double t) => DrawerSide[i] * (DrawerReachX(i, t) - x) < BodyHalf;

        // Seconds the drawer's reach stays short of a body at x (0.02 s steps): 0 while it is not, a whole cycle if always.
        public static double DrawerClearFor(int i, double x, double t)
        {
            if (DrawerBlocked(i, x, t)) return 0;
            for (double s = 0.02; s < DrawerCycle; s += 0.02) if (DrawerBlocked(i, x, t + s)) return s;
            return DrawerCycle;
        }

        // The length of the way along which a body meets drawer i's sweep (its box and the body's half either end), and
        // whether a body walking the line x at v from that stretch's south end now is past it before the reach comes to it
        // (every 0.01 s, and at the end).
        public static double DrawerPassLong => DrawerLong + 2 * BodyHalf;

        public static bool DrawerSafeToCross(int i, double x, double t, double v)
        {
            double cross = DrawerPassLong / Math.Max(v, 1e-3);
            for (double s = 0; s < cross; s += 0.01) if (DrawerBlocked(i, x, t + s)) return false;
            return !DrawerBlocked(i, x, t + cross);
        }

        // Warn in the last second of the rest, Stop while out or moving, Off in the cabinet.
        public static Cue DrawerCue(int i, double t) => DrawerWarn(i, t) ? Cue.Warn : DrawerOut(i, t) > 0 ? Cue.Stop : Cue.Off;

        // ------------------------------------------------------------------ V21 wind jets (F; R928, v6 4)

        // Two jets (VaultWindJet), jet i a wall WindWallThick thick and WindWallTall tall with a nozzle picture on side WindSide[i]
        // of cell WindCell[i]; its box is the cell (WindZ0..WindZ1) by the walk's width by WindBoxTall over the roof. The cycle
        // (WindCycle) starts idle: idle WindIdleSeconds, warning WindWarnSeconds, blowing WindBlowSeconds; jet i's events come
        // WindPhase[i] earlier (half a cycle apart). While it blows, the authority carries every character in the box across the
        // walk, toward WindDirection (away from the jet), at WindDrift m/s (x WindAirScale in the air): off the cell's open edge
        // unless they lean into it or cross while it is not blowing (a fall respawns at CP4). The nozzle's lamp (WindCue): Go
        // while idle, Warn in the warning, Stop while it blows; streak pictures show while it blows.
        // R990 (4) (the user 12-02: "바람이 폰을 미는 힘을" stronger): WindDrift 3.2 -> 3.5, the most the design keeps - still under
        // SprintSpeed (a sprinter leaning in holds on the floor), a standing body carried 5.6 m of the walk's 6 in a blow.
        public static readonly double[] WindPhase = { 0.0, 2.2 };
        public static readonly int[] WindSide = { SideEast, SideWest }, WindCell = { 1, 3 };
        public const double WindCycle = 4.4, WindIdleSeconds = 2.1, WindWarnSeconds = 0.7, WindBlowSeconds = 1.6, WindDrift = 3.5,
                            WindAirScale = 1.2, WindBoxTall = 2.5, WindWallThick = 0.6, WindWallTall = 3;

        static double WU(int i, double t) => Wrap(t + WindPhase[i], WindCycle);

        // The jet's cell along the way.
        public static double WindZ0(int i) => RoofCellZ0(WindCell[i]);

        public static double WindZ1(int i) => RoofCellZ1(WindCell[i]);

        // Which way jet i blows along x: -1 toward -x (the east jet), +1 toward +x (the west jet).
        public static int WindDirection(int i) => -WindSide[i];

        public static bool WindBlowing(int i, double t) => WU(i, t) >= WindIdleSeconds + WindWarnSeconds;

        // The warning before it blows.
        public static bool WindWarning(int i, double t)
        {
            double u = WU(i, t);
            return u >= WindIdleSeconds && u < WindIdleSeconds + WindWarnSeconds;
        }

        // Seconds until the jet next blows (0 while it blows), and seconds it still blows (0 while it does not).
        public static double WindCalmFor(int i, double t) => Math.Max(0, WindIdleSeconds + WindWarnSeconds - WU(i, t));

        public static double WindBlowsFor(int i, double t) => WindBlowing(i, t) ? WindCycle - WU(i, t) : 0;

        // The nozzle's lamp.
        public static Cue WindCue(int i, double t) => WindBlowing(i, t) ? Cue.Stop : WindWarning(i, t) ? Cue.Warn : Cue.Go;

        // The length of the way along which a body is in jet i's box (the cell and the body's half either end), and whether
        // a body stepping into that stretch now at v is out of it before the jet blows.
        public static double WindPassLong => RoofCellLong + 2 * BodyHalf;

        public static bool WindSafeToCross(int i, double t, double v) => WindCalmFor(i, t) >= WindPassLong / Math.Max(v, 1e-3);

        // ------------------------------------------------------------------ V22 the great scales (H; R928, v6 5)

        // Four round pans (VaultScales; decks ScalePanDiameter round and ScalePanThick thick, no rails) hang over the chasm in a
        // 2 x 2: columns at x -+ScalePanX (ScaleWest, ScaleEast), rows at z ScaleSouthZ and ScaleNorthZ (ScaleSouth, ScaleNorth) -
        // ScaleGap from the terrace, between the rows, between the columns and to the mint landing, each on its middle line.
        // The terrace's north edge and the mint landing's south edge are open only at the launch lips, |x -+ ScalePanX| <=
        // ScaleLipHalf.
        // R928 (the user, 2026-11-29, after the first build: "4개의 저울판이 너무 가까이 붙어있어. 유저가 점프+슬라이딩을 통해서만
        // 각각의 저울판을 건널 수 있는 너비로 수정해줘"): ScaleGap 3.3 m (was 0.8, 0.9 and 1.0 m). A sprint jump alone falls short
        // of it even onto a pan ScaleRiseMax lower (JumpReach: 2.79 m); a jump with a dive in the air (the left click, then the
        // belly slide onto the pan; JumpDiveReach with DiveChest) clears it onto a level pan at a run and onto a pan ScaleRiseMax
        // higher at a sprint. So every hop of the scales is a jump and a dive, and the riders' weight decides how hard: a pan its
        // riders sank is easy to reach, one standing high asks for the sprint too.
        // A NoClimb post ScalePostDiameter round stands in the middle (ScalePostX, ScalePostZ); the yoke over it (a picture) tilts
        // with the state, and the chains and hooks are pictures riding the pans.
        // The state is a roll and a pitch, each in -1..1, and no function of the clock alone (a StateDrivenMover): pan (column,
        // row) has its top at Terrace - ScaleArm (column roll + row pitch), so a pan sinks when its side is the heavier; pans in
        // one row or column move against each other, the diagonal one the most (+-2 ScaleArm at the most). The targets:
        // ScaleRollTarget from the riders on the east pans less those on the west ones (ScaleGain each), ScalePitchTarget from
        // the north ones less the south ones, each with a gentle sway on the clock (ScaleSway, ScaleRollSwayPeriod and
        // ScalePitchSwayPeriod, a quarter turn apart) so that a lone player still meets moving pans. The authority steps each
        // toward its target every FixedUpdate by ScaleStep - a'' = w^2 (a* - a) - 2 z w a' (ScaleOmega, ScaleDamping) - and sends
        // the two; the other PCs ease to them.
        // Two pans next to each other, and a ledge and its pan, never differ by more than ScaleRiseMax. A fall is the pit's, CP5.
        public const float ScalePanDiameter = 6.5f, ScalePanThick = 0.4f;
        public const double ScaleGap = 3.3;
        public const float ScalePanX = (float)(ScalePanDiameter / 2 + ScaleGap / 2);   // centres x -+4.9
        public const float ScaleArm = 0.25f, ScaleGain = 0.5f, ScaleSway = 0.35f;
        public const float ScaleRollSwayPeriod = 7f, ScalePitchSwayPeriod = 5.5f, ScaleOmega = 3f, ScaleDamping = 0.45f;
        public const int ScaleWest = -1, ScaleEast = 1, ScaleSouth = -1, ScaleNorth = 1;
        public const double ScalePanRadius = ScalePanDiameter / 2, ScaleSouthZ = ChasmZ0 + ScaleGap + ScalePanRadius,
                            ScaleNorthZ = ScaleSouthZ + ScalePanDiameter + ScaleGap, ScaleLipHalf = 1.6, ScalePostDiameter = 1.0,
                            ScalePostX = 0, ScalePostZ = (ScaleSouthZ + ScaleNorthZ) / 2, ScaleRiseMax = 2 * ScaleArm;

        // A pan's centre: column -1 west, +1 east; row -1 south (138.55), +1 north (148.35).
        public static float ScalePanCentreX(int column) => column * ScalePanX;

        public static float ScalePanCentreZ(int row) => (float)(row < 0 ? ScaleSouthZ : ScaleNorthZ);

        // The top of pan (column, row) at the state (roll, pitch): level at Terrace.
        public static float ScalePanTop(int column, int row, float roll, float pitch) => (float)Terrace - ScaleArm * (column * roll + row * pitch);

        // Where the roll heads at t with `east` riders on the two east pans and `west` on the two west ones, and the pitch with
        // `north` on the two north pans and `south` on the two south ones: the weights' pull and the clock's sway, within -1..1.
        public static float ScaleRollTarget(int east, int west, double t) =>
            (float)Clamp(ScaleGain * (east - west) + ScaleSway * Math.Sin(2 * Math.PI * Wrap(t, ScaleRollSwayPeriod) / ScaleRollSwayPeriod), -1, 1);

        public static float ScalePitchTarget(int north, int south, double t) =>
            (float)Clamp(ScaleGain * (north - south)
                         + ScaleSway * Math.Sin(2 * Math.PI * Wrap(t, ScalePitchSwayPeriod) / ScalePitchSwayPeriod + Math.PI / 2), -1, 1);

        // One step of dt seconds of a state (the roll or the pitch) toward its target: a'' = w^2 (a* - a) - 2 z w a' by
        // semi-implicit Euler (the speed first, then the state with the new speed), the state kept within -1..1 and its speed
        // zeroed at a stop (a speed into the stop; one away from it is kept).
        public static void ScaleStep(ref float angle, ref float speed, float target, float dt)
        {
            speed += (ScaleOmega * ScaleOmega * (target - angle) - 2f * ScaleDamping * ScaleOmega * speed) * dt;
            angle += speed * dt;
            if (angle >= 1f)
            {
                angle = 1f;
                if (speed > 0f) speed = 0f;
            }
            else if (angle <= -1f)
            {
                angle = -1f;
                if (speed < 0f) speed = 0f;
            }
        }

        // Whether (x, z) lies over pan (column, row)'s deck.
        public static bool ScaleOverPan(int column, int row, double x, double z)
        {
            double dx = x - ScalePanCentreX(column), dz = z - (row < 0 ? ScaleSouthZ : ScaleNorthZ);
            return dx * dx + dz * dz <= ScalePanRadius * ScalePanRadius;
        }

        // The gaps between the round rims, d metres off the middle line: a ledge (the terrace's edge, the mint landing's) and
        // its pan (d off the pan's line along z); a column's two pans (the same line); a row's two pans (d off their line
        // along x). ScaleGap on the lines (R928).
        public static double ScaleLedgeGap(double d) => ScaleSouthZ - ScalePanRadius - ChasmZ0 + RimSetback(ScalePanRadius, d);

        public static double ScaleRowGap(double d) => ScaleNorthZ - ScaleSouthZ - 2 * ScalePanRadius + 2 * RimSetback(ScalePanRadius, d);

        public static double ScaleColumnGap(double d) => 2 * ScalePanX - 2 * ScalePanRadius + 2 * RimSetback(ScalePanRadius, d);

        // How far a run hop at v carries onto a top `rise` higher (lower: negative; 0 if it is over the jump's apex), and
        // whether that takes it over `gap`.
        public static double ScaleHopReach(double rise, double v) => JumpReach(rise, v);

        public static bool ScaleHopOk(double rise, double gap, double v) => ScaleHopReach(rise, v) >= gap;

        // R928: the same with a dive DiveAfter after take-off - how far the chest lands (the hips' reach and DiveChest), and
        // whether that is over `gap`: the way every hop of the scales is made.
        public static double ScaleDiveReach(double rise, double v) => JumpDiveReach(rise, v) + DiveChest;

        public static bool ScaleDiveOk(double rise, double gap, double v) => ScaleDiveReach(rise, v) >= gap;

        // ------------------------------------------------------------------ V15 the ramp's rolls (J)

        // A RollingSpawner - the grand stair's random rolls, RollingSchedule's three rules keeping a lane free to step aside
        // into - configured from these (RollingSpawner's code-side Configure). Big rolls are gold coins on edge (RollBigDiameter
        // round, RollBigThick across the lane: step aside), small ones gold bar logs (RollSmallDiameter round, RollSmallLength
        // across the lane), rolling RollSpeed down the way (-z) out of holes that glow RollWarning before. A big one knocks down
        // (RollBigKnockdown) and pushes back down the way, a small one staggers (RollSmallPush, RollSmallLift). Every PC draws a
        // roll alike from the section's seed and the spawner's salt; only the authority hits.
        //   ramp     the coin chute ramp: RampRollLaneX, its three thirds, out of holes at RampRollHoleZ by its top into a grate at
        //            RampRollDrainZ by its foot, along the ramp's own slope (RampRollProfile*). A big one pushes RampRollBigPush back
        //            down the ramp and RampRollBigLift up.
        // R927 (v5 4.5): the ramp's profile is the ramp's own line, (RampZ1, Finale) to (RampZ0, Terrace); corners 0.4 m inside
        // the ramp's ends floated a roll 0.07 m over the ramp by the holes and sank it 0.07 m into it by the grate.
        // A coin is a disc to RollingSpawner (a roll shorter across than it is round): its body a drum and its strike reaching
        // RollStrikeReach past its rim and its two faces - so a body RollBigThick / 2 + RollStrikeReach off the coin's mid-plane,
        // its middle CoinDodge off the lane's line, is passed, inside its own 2.6 m lane (step aside). A bar is a log: struck
        // RollStrikeReach round it over RollSmallLength, all but 0.1 m of its lane (up the ramp a hop cannot clear one - the
        // slope rises under it - so there change lanes, as the ramp's sign says).
        // R928 (v6 6): the ramp moved with the mint (z 153.5..165.5, its top the balcony), its rolls as v5's; the east gallery
        // and its spawner are gone.
        public const double RollStrikeReach = 0.12;
        public static double CoinDodge => RollBigThick / 2 + RollStrikeReach + BodyHalf;
        public const double RollSpeed = 4.5, RollWarning = 0.8, RollLaneWide = 2.6, RollBigDiameter = 1.6, RollBigThick = 0.4,
                            RollSmallDiameter = 0.5, RollSmallLength = 2.4, RollBigKnockdown = 1.0, RollSmallPush = 3, RollSmallLift = 1;
        public static readonly double[] RampRollLaneX =
            { RampX0 + (RampX1 - RampX0) / 6, (RampX0 + RampX1) / 2, RampX1 - (RampX1 - RampX0) / 6 };
        // R927 (the first bot probe, 11-29): a coin pushes RampRollBigPush 4 and lifts RampRollBigLift 1, not the spec's 6 and 2 -
        // with those a knocked-down pawn slid 6.5-7.5 m back down the slope, one to the ramp's foot at 10 m/s (a fling).
        public const double RampRollHoleZ = RampZ1 - 0.4, RampRollDrainZ = RampZ0 + 0.4, RampRollMinGap = 1.4, RampRollMaxGap = 2.2,
                            RampRollBigPush = 4, RampRollBigLift = 1;
        public static readonly double[] RampRollProfileZ = { RampZ1, RampZ0 }, RampRollProfileY = { Finale, Terrace };
        public const int RampRollSalt = 2;

        // The rules the spawner hands RollingSchedule (RollingSpawner.OnSection: its lanes and gaps, the rest the defaults).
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

        // ------------------------------------------------------------------ V10' the round vault door (K: R725's time-lock door, scaled)

        // The door wall round a circular opening (radius DoorOpeningRadius, its centre DoorCentreAbove over the floor on the
        // corridor's middle line, so the floor cuts it and the sill is flat for |x| <= DoorSillHalf).
        // R1003 (12-04, the user: "금고실 문도 아주 크게 해서 지금은 굴러 가는데 실제 금고 같이 열리는 걸로"): a bank vault's
        // round door on a hinge instead of R928's disc rolling into a pocket. The leaf hangs on a vertical hinge post on the
        // wall's south face east of the opening (DoorHingeX, DoorHingeAhead out from the wall) and swings DoorSwingDegrees out
        // over the balcony, its free west edge first (the user's choice: "발코니 쪽"). The leaf: a round plate (DoorRadius,
        // DoorThick) standing DoorGap off the wall, cut flat DoorFloorGap over the floor, and behind it the plug that fills the
        // bore when shut (DoorPlugThick deep, tapering DoorPlugRadius -> DoorPlugBackRadius, so it swings clear of the bore's
        // west edge). The period starts as the leaf starts swinging open: swing open (DoorSwing, a heavy start and stop over
        // DoorSwingRamp), open, swing shut, shut (DoorShutHold). The looks inside the shut time: through the DoorUnlock s before
        // the swing the handle wheel turns DoorWheelTurns and the bolts on the leaf's face draw in; through the DoorLock s after
        // it they shoot out and the wheel turns back (DoorWheelTurn, DoorBoltsIn: the model's, no collider). The countdown
        // lamps "3 · 2 · 1" over the door through the last three seconds before it is passable, the closing warning through
        // the passable time's last DoorClosingWarnSeconds. The swinging leaf shoves whoever it sweeps (a shell turning with it)
        // along its sweep, DoorShovePush at most and DoorShoveLift up, never a knockdown, and lets them through it as it goes
        // (shoveThrough), so it never pins anyone against the wall or the hinge.
        // Passable while the leaf is BodyHalf past the middle line at every body height (R928's rule): judged at DoorPassHeight
        // = min(DoorCentreAbove, HammerBodyTop) over the floor, where the leaf (and its plug) reaches furthest west of the
        // heights a body has, and where DoorPassWidth - the opening's half chord there and BodyHalf - must be clear.
        public const double DoorPeriod = 10, DoorSwing = 2.2, DoorSwingRamp = 0.8, DoorOpenHold = 2.8, DoorSwingDegrees = 90,
                            DoorRadius = 3.5, DoorThick = 0.65, DoorGap = 0.1, DoorFloorGap = 0.03,
                            DoorPlugThick = 0.5, DoorPlugRadius = 3.12, DoorPlugBackRadius = 2.95,
                            DoorOpeningRadius = 3.2, DoorCentreAbove = 1.6,
                            DoorHingeX = 3.75, DoorHingeAhead = 0.95, DoorHingeRadius = 0.25, DoorHingeTall = 4.4,
                            DoorPassHeight = DoorCentreAbove < HammerBodyTop ? DoorCentreAbove : HammerBodyTop,
                            DoorClosingWarnSeconds = 1.0, DoorShovePush = 4.5, DoorShoveLift = 0.5,
                            DoorUnlock = 1.2, DoorLock = 1.0, DoorWheelTurns = 1.5;
        public const double DoorZ = (DoorWallZ0 + DoorWallZ1) / 2;   // the doorway's middle, 178.9
        public const double DoorHingeZ = DoorWallZ0 - DoorHingeAhead;   // the hinge's axis, 177.45
        // The leaf in the hinge's frame (+z towards the wall, 0 on the hinge's axis): the plate's face and back, the plug's back.
        public const double DoorLeafZ0 = DoorHingeAhead - DoorGap - DoorThick, DoorLeafZ1 = DoorHingeAhead - DoorGap,
                            DoorPlugZ1 = DoorLeafZ1 + DoorPlugThick;
        public static double DoorShutHold => DoorPeriod - DoorOpenHold - 2 * DoorSwing;   // 2.8
        // The furthest any of the leaf reaches from the hinge's axis (its free edge, the plate's back corner at the centre's
        // height), what the balcony's depth leaves room for (7.30 of 8.5 - DoorHingeAhead).
        public static double DoorSweep => Hyp(DoorHingeX + DoorRadius, DoorLeafZ1);

        // Half the width of the flat sill: the opening's chord at the floor (2.77).
        public static double DoorSillHalf => Math.Sqrt(DoorOpeningRadius * DoorOpeningRadius - DoorCentreAbove * DoorCentreAbove);

        // The clear width that makes the door passable: the opening's half chord DoorPassHeight up and BodyHalf (3.48).
        public static double DoorPassWidth
        {
            get
            {
                double y = DoorPassHeight - DoorCentreAbove;
                return Math.Sqrt(DoorOpeningRadius * DoorOpeningRadius - y * y) + BodyHalf;
            }
        }

        // 0 shut .. 1 swung open.
        public static double DoorOpen(double t)
        {
            double u = Wrap(t, DoorPeriod);
            if (u < DoorSwing) return SortingYardRules.Profile(u, DoorSwing, DoorSwingRamp);
            u -= DoorSwing;
            if (u < DoorOpenHold) return 1;
            u -= DoorOpenHold;
            if (u < DoorSwing) return 1 - SortingYardRules.Profile(u, DoorSwing, DoorSwingRamp);
            return 0;
        }

        // The leaf's turn about the hinge's vertical axis (degrees, Unity's: about +y, negative swings the free west edge
        // south, out over the balcony).
        public static double DoorAngle(double t) => -DoorSwingDegrees * DoorOpen(t);

        // How far east (x) the leaf leaves the doorway clear DoorPassHeight over the floor, swung `open` (0..1) of the way:
        // the westmost of its plate's and plug's west corners there, turned about the hinge.
        public static double DoorLeafWest(double open)
        {
            double y = DoorPassHeight - DoorCentreAbove, a = DoorSwingDegrees * open * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            double west = double.MaxValue;
            foreach (var (r, z) in new[] { (DoorRadius, DoorLeafZ0), (DoorRadius, DoorLeafZ1), (DoorPlugRadius, DoorLeafZ1), (DoorPlugBackRadius, DoorPlugZ1) })
            {
                double x = -(Math.Sqrt(r * r - y * y) + DoorHingeX);
                west = Math.Min(west, DoorHingeX + x * c - z * s);
            }
            return west;
        }

        // The doorway's clear width DoorPassHeight over the floor: from the opening's west edge to the leaf (or the opening's
        // east edge, if the leaf is past it).
        public static double DoorClearWidth(double t)
        {
            double y = DoorPassHeight - DoorCentreAbove;
            double half = Math.Sqrt(DoorOpeningRadius * DoorOpeningRadius - y * y);   // 3.17
            return Math.Max(0, Math.Min(half, DoorLeafWest(DoorOpen(t))) + half);
        }

        // Seconds into the period from which, and until which, the clear width is at least DoorPassWidth.
        public static readonly double DoorPassableStart = FindPassableStart();
        public static double DoorPassableEnd => 2 * DoorSwing + DoorOpenHold - DoorPassableStart;

        static double FindPassableStart()
        {
            double lo = 0, hi = DoorSwing;
            for (int k = 0; k < 60; k++)
            {
                double mid = (lo + hi) / 2;
                if (DoorClearWidth(mid) >= DoorPassWidth) hi = mid;
                else lo = mid;
            }
            return hi;
        }

        // The looks (R1003, no collider: the leaf model's wheel and bolts). The bolts on the leaf's face, 0 shot out (locked)
        // .. 1 drawn in: in over the last 60 % of the unlocking wheel's turn, out over the first 60 % of the locking one's.
        public static double DoorBoltsIn(double t)
        {
            double u = Wrap(t, DoorPeriod), shut = 2 * DoorSwing + DoorOpenHold;
            if (u >= DoorPeriod - DoorUnlock) return Smooth(((u - (DoorPeriod - DoorUnlock)) / DoorUnlock - .4) / .6);
            if (u < shut) return 1;
            if (u < shut + DoorLock) return 1 - Smooth((u - shut) / DoorLock / .6);
            return 0;
        }

        // The handle wheel's turn in turns (0 locked .. DoorWheelTurns unlocked): turned through the unlocking, back through the
        // locking.
        public static double DoorWheelTurn(double t)
        {
            double u = Wrap(t, DoorPeriod), shut = 2 * DoorSwing + DoorOpenHold;
            if (u >= DoorPeriod - DoorUnlock) return DoorWheelTurns * Smooth((u - (DoorPeriod - DoorUnlock)) / DoorUnlock);
            if (u < shut) return DoorWheelTurns;
            if (u < shut + DoorLock) return DoorWheelTurns * (1 - Smooth((u - shut) / DoorLock));
            return 0;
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

        // ------------------------------------------------------------------ V20 the chess trap board (L)

        // The board BoardX0..BoardX1 by BoardZ0..BoardZ1 at Finale: BoardFiles files (x in BoardSquare steps, file 1 west) by
        // BoardRanks ranks (z in BoardSquare steps, rank 1 south). Ranks 1 and 8 are fixed floor; ranks 2..7 are 48 tiles BoardTile
        // x BoardTileThick x BoardTile, each on a VaultMover turning down BoardTileDegrees about its west edge. Every BoardPeriod
        // one pattern n (BoardPatternAt) runs: the warning (the tiles' rims blink), the open stroke, the open hold, the close
        // stroke, the rest (smoothstep strokes). Its kind and centre come from a fixed integer hash of n (SeededSchedule.Hash
        // with BoardSalt, no random and no seed: every PC and every round alike): a rook's rank (one of ranks 2..7,
        // BoardShareRookRank of the patterns and never two in a row), a rook's file (one file across ranks 2..7), a bishop's
        // diagonals through a centre square in ranks 2..7 (the centre too), a knight's squares round a centre within ranks 2..7
        // (the centre too). Every open tile keeps a shut one beside it, so a warned pawn steps off in the warning even at a
        // run. A fall respawns at CP7 from the board's own kill volume. Each tile's rim: Warn while warned, Stop while it opens,
        // hangs open or closes, Off otherwise.
        // R928 (v6 6): the board as v5's, moved to z 172..184 at y 8 (later z 179.4..191.4; R929: at the finale's 9.6).
        public const int BoardFiles = 8, BoardRanks = 8;
        public const double BoardX0 = -CorridorHalf, BoardX1 = CorridorHalf, BoardZ0 = DoorWallZ1, BoardZ1 = BoardZ0 + 12, BoardSquare = 1.5,
                            BoardTile = 1.48, BoardTileThick = 0.3, BoardTileDegrees = 90, BoardWallTop = Finale + 6, BoardPeriod = 3.2,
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

        // ------------------------------------------------------------------ the careful run (a model; R928, R929)

        // For the Core tests and the bots' report; not used in play. One careful, clean run alone at speed v from the entry at
        // clock t0, beat by beat: the walk at v along the way (the east coin lane, the bridge's middle line, the file that lets
        // a pawn up the soonest, the walk's middle line, the east pans, the ramp's east lane, the doorway, file e), a pawn's
        // climb, the drop's fall, and a wait wherever a timed device would not let it through -
        //   coins    at each take-off edge until the hop lands and clears its gem (CoinHopGoes);
        //   bridge   (R929) at each of its four hops - J1's edge, the two seams, coin 3's edge - until the coin it lands on (at
        //            coin 3's edge the one it leaves) keeps its rim at most BridgeCalmRim fast through the hop
        //            (BridgeCoinCalmFor); the seams lie in the hammers' zones, so there it waits at the zone's line until that
        //            holds and the zone is crossed inside one clear window too - a piece too slow for a window sprints through
        //            the zone (its pace x SprintSpeed / RunSpeed);
        //   climb    (R929) at the foot of the file that lets a pawn up the soonest, until a pawn's climb up it meets no punch
        //            ClimbSafeMargin either side (ClimbClearIn);
        //   roof     at each cell's line until it passes the drawer's sweep (DrawerSafeToCross) or is out of the jet's box
        //            before it blows (WindSafeToCross);
        //   balcony  at the doorway until the door is passable for the whole way through the wall and not yet in its closing
        //            warning;
        //   board    at each tile's edge until the tile stays shut for as long as a part of the body is over it.
        // The scales and the rolls cost no wait: alone, the next top is always within the hop's reach on a pan's middle line
        // (the Core test "Royal vault scales"), and a roll is stepped aside from. No carry by the coins, no speeding up, turning
        // or jumping. beatSeconds, when given (BeatName.Length long), takes each beat's seconds. Waits tick in 0.01 s steps.
        public static double CarefulRunSeconds(double t0, double v, double[] beatSeconds = null)
        {
            var beat = beatSeconds ?? new double[BeatName.Length];
            for (int i = 0; i < beat.Length; i++) beat[i] = 0;
            double t = t0, lane = TowerLaneX;
            // the forecourt, by CP0 to the east lane's take-off edge
            t += (Hyp(RouteX[1] - RouteX[0], RouteZ[1] - RouteZ[0]) + Hyp(lane - RouteX[1], ForecourtZ1 - RouteZ[1])) / v;
            t = Lap(beat, BeatForecourt, t0, t);
            // the coins, up the east lane
            double z, from = t;
            t += CoinsCarefulSeconds(t, v, SideEast);
            from = Lap(beat, BeatCoins, from, t);
            // J1, from the east landing to the crossing on its north edge, the body's front at the edge
            t += Hyp(lane - BridgeCoinX, J1Z1 - BodyHalf - J1Z0) / v;
            from = Lap(beat, BeatJ1, from, t);
            // the bridge: the hop onto coin 1 while it is calm; each hammer's zone inside one clear window, its seam's hop onto
            // a calm coin; the hop off coin 3 while it is calm
            double hop = BridgeHopLong / v;
            for (int n = 0; n < 2000 && BridgeCoinCalmFor(0, t, BridgeCalmRim) < hop; n++) t += 0.01;
            t += hop;
            z = BridgeZ0 + BridgeSeam + BodyHalf;
            for (int i = 0; i < HammerAxleZ.Length; i++)
            {
                double line = HammerAxleZ[i] - HammerZoneHalf, pace = 2 * HammerZoneHalf / v <= HammerClearWindow ? v : v * SprintSpeed / RunSpeed;
                double cross = 2 * HammerZoneHalf / pace, toHop = (BridgeSeamZ(i) - BridgeSeam / 2 - BodyHalf - line) / pace, seamHop = BridgeHopLong / pace;
                t += (line - z) / v;
                for (int n = 0; n < 2000 && !(HammerClearFor(i, t) >= cross && BridgeCoinCalmFor(i + 1, t + toHop, BridgeCalmRim) >= seamHop); n++) t += 0.01;
                t += cross;
                z = HammerAxleZ[i] + HammerZoneHalf;
            }
            t += (BridgeZ1 - BridgeSeam - BodyHalf - z) / v;
            for (int n = 0; n < 2000 && BridgeCoinCalmFor(BridgeCoinCount - 1, t, BridgeCalmRim) < hop; n++) t += 0.01;
            t += hop;
            from = Lap(beat, BeatBridge, from, t);
            // the landing to the file that lets a pawn up the soonest, and up the face
            double fileX = SoonestFile(t, v, BridgeCoinX, BridgeZ1 + BodyHalf, out double latch);
            t = latch + ClimbSeconds(FaceTop - FaceFoot, 1);
            from = Lap(beat, BeatClimb, from, t);
            // the roof: from where it stands up to the walk's middle line, then cell by cell
            double x = fileX;
            z = FaceZ + BodyHalf;
            for (int c = 0; c < RoofCellCount; c++)
            {
                int device = Array.IndexOf(RoofCellWind[c] ? WindCell : DrawerCell, c);
                double pass = RoofCellWind[c] ? WindPassLong : DrawerPassLong, line = (RoofCellZ0(c) + RoofCellZ1(c) - pass) / 2;
                t += Hyp(RoofWalkX - x, line - z) / v;
                x = RoofWalkX;
                for (int n = 0; n < 2000 && !(RoofCellWind[c] ? WindSafeToCross(device, t, v) : DrawerSafeToCross(device, x, t, v)); n++) t += 0.01;
                t += pass / v;
                z = line + pass;
            }
            t += (RoofZ1 - z) / v;
            from = Lap(beat, BeatRoof, from, t);
            // the drop (carried on at v through the fall) and the terrace to the east launch lip
            double fall = FallSeconds(Roof - Terrace);
            t += fall + Hyp(ScalePanX - RoofWalkX, ChasmZ0 - (RoofZ1 + v * fall)) / v;
            from = Lap(beat, BeatTerrace, from, t);
            // the scales, over the east pans
            t += (ChasmZ1 - ChasmZ0) / v;
            from = Lap(beat, BeatScales, from, t);
            // the mint landing to the ramp's east lane, and the ramp
            double rampX = RampRollLaneX[RampRollLaneX.Length - 1];
            t += Hyp(ScalePanX - rampX, MintLandingZ1 - MintLandingZ0) / v;
            from = Lap(beat, BeatMintLanding, from, t);
            t += RampWalk / v;
            from = Lap(beat, BeatRamp, from, t);
            // the balcony to the doorway, and through the wall
            double through = (DoorWallZ1 - DoorWallZ0 + 2 * BodyHalf) / v;
            t += Hyp(rampX, DoorWallZ0 - BodyHalf - BalconyZ0) / v;
            for (int n = 0; n < 2000 && DoorPassableFor(t) < Math.Max(through, DoorClosingWarnSeconds + 0.01); n++) t += 0.01;
            t += through;
            from = Lap(beat, BeatBalcony, from, t);
            // the board up file e: the body wholly on a square before it steps onto the next
            int file = BoardFileAt(RouteX[RouteX.Length - 2]);
            double over = (BoardSquare + 2 * BodyHalf) / v;
            z = DoorWallZ1 + BodyHalf;
            for (int rank = 2; rank <= BoardRanks; rank++)
            {
                double line = BoardZ0 + BoardSquare * (rank - 1) - BodyHalf;
                t += (line - z) / v;
                z = line;
                for (int n = 0; n < 2000 && BoardShutFor(file, rank, t) < over; n++) t += 0.01;
            }
            t += (BoardZ1 - z) / v;
            from = Lap(beat, BeatBoard, from, t);
            // the runout
            t += (ExitZ - BoardZ1) / v;
            Lap(beat, BeatRunout, from, t);
            return t - t0;
        }

        // The coins alone, from the forecourt's edge to J1's at v from clock t0 along the lane's line: each hop the moment the hips
        // reach the take-off edge, waiting there (0.01 s steps) while the hop would not land or would meet its gem
        // (CoinHopGoes). The fixed, gem-free hops cost nothing over the run.
        public static double CoinsCarefulSeconds(double t0, double v, int side = SideEast)
        {
            double t = t0, z = TowerFieldZ0;
            for (int k = 0; k <= TowerCount; k++)
            {
                double edge = TowerFarZ(k);
                t += (edge - z) / v;
                z = edge;
                for (int n = 0; n < 2000 && !CoinHopGoes(k, side, t, v); n++) t += 0.01;
            }
            return t + (TowerFieldZ1 - z) / v - t0;
        }

        // Books the seconds from `from` to `t` to a beat; returns t.
        static double Lap(double[] beat, int index, double from, double t)
        {
            if (index < beat.Length) beat[index] += t - from;
            return t;
        }

        // From (x, z) on the landing at t across to the face's foot at the file that lets a pawn up the soonest (R929: its climb
        // clear of every punch, ClimbSafeMargin either side); its middle, and (latch) when the pawn latches there.
        static double SoonestFile(double t, double v, double x, double z, out double latch)
        {
            double best = double.MaxValue, fileX = ClimbFileX(ClimbFiles / 2);
            for (int k = 0; k < ClimbFiles; k++)
            {
                double s = t + Hyp(ClimbFileX(k) - x, ClimbStandZ - z) / v;
                s += ClimbClearIn(k, s, ClimbUpSpeed, ClimbSafeMargin);
                if (s < best)
                {
                    best = s;
                    fileX = ClimbFileX(k);
                }
            }
            latch = best;
            return fileX;
        }
    }
}

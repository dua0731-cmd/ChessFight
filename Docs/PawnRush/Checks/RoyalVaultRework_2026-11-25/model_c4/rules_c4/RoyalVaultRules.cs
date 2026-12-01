using System;

namespace ChessFight.Network
{
    // The Royal Vault, R841: the concept-art rework (Docs/PawnRush/PAWN_RUSH_ROYAL_VAULT_SPEC_v3.md) of R725's grey-box draft for
    // the late obstacle slot (slot 5's drafts, after the observatory). The layout the builder places by, the timing of every
    // machine and the look-ahead queries the cues, validators and bots ask, worked out from numbers alone so every PC moves the
    // vault alike from the shared obstacle clock and the Core tests check it without Unity. The builder, the components, the
    // validators and the bots read these names and never retype a number.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. Entry (0, 0, 0) in the middle of the 12 m
    //           threshold, exit (ExitX, ExitY, ExitZ), exit yaw 0. Tiers Ground 0, Gallery 4, Roof 8 (RoofHigh 8.5), Terrace 6.
    //   flow    the forecourt, fork 1 (the coin stacks, near and hard | the low path's lifting bars and vault-door leaves, far
    //           and easy), J1, fork 2 at J1 as the art draws it (the dial walkway's hammers, a climb up a chest of drawers and
    //           the roof's drawers, near and hard | a backward bridge belt, the crown press court, the leaf strip and a stair,
    //           far and easy), both merging on the terrace, then a level runout, the open "7" arch and the exit. No door (D9).
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. A machine's phase is added to the clock,
    //           Wrap(t + phase): a positive phase makes that machine's events happen earlier.
    //   cues    one look for every gameplay cue (Cue): Off hidden, Go green ("go now"), Warn red blinking at 4 Hz ("about to
    //           move"), Stop red ("moving or occupied").
    // Trapezoid motions reuse SortingYardRules.Profile. The movement numbers (run, sprint, jump, climb) are the Pawn Rush pawn's;
    // the piece multipliers are ChessPieces'.
    public static class RoyalVaultRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        // ------------------------------------------------------------------ frame, tiers and the shell (section frame, metres)

        public const double Ground = 0, Gallery = 4, Roof = 8, RoofHigh = 8.5, Terrace = 6;
        public const double ExitX = 0, ExitY = Terrace, ExitZ = 137, StartX = 0, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, BodyHalf = 0.3;
        // The hall: walls WallThick thick outside x HallX0..HallX1 from PitBottom to ShellTop; the south wall (z 0..SouthWallZ1)
        // beside the 12 m entry (|x| > EntryHalf), under a lintel from EntryLintelY (the Mid corridor's lid); the north wall
        // (from NorthWallZ0) beside the runout (|x| > RunoutHalf), whose own walls stand RunoutHalf..+WallThick from the floor to
        // RunoutWallTop (the exit floor and the Late corridor's 7.5 m lid). Nothing solid outside z 0..ExitZ but the south walls.
        public const double HallX0 = -22, HallX1 = 26, WallThick = 0.6, EntryHalf = 6, SouthWallZ1 = 0.6, NorthWallZ0 = 121,
                            ShellTop = 30, EntryLintelY = 6.5, RunoutWallTop = 13.5;
        // The pit: a fall ends in the kill volume (x HallX0..HallX1, y KillY0..KillY1, z KillZ0..KillZ1) and respawns after
        // KillRespawnSeconds (KillVolume's default); a catch-all lies at CatchY0..PitBottom. Deep-vault dressing is colliderless
        // pictures under DressingTop, its floor picture at DeepFloorY, and nothing flat within ClearBelow under a path.
        public const double KillY0 = -8, KillY1 = -4, KillZ0 = SouthWallZ1, KillZ1 = NorthWallZ0, KillRespawnSeconds = 1.5,
                            PitBottom = -40, CatchY0 = -42, DressingTop = -8, DeepFloorY = -30, ClearBelow = 12;
        // A rail is a 1.2 m NoClimb rail 0.3 m thick, standing just outside the floor edge it guards.
        public const double RailTall = 1.2, RailThick = 0.3;
        // Stairs: risers of StairRiser on treads of StairTread (18.4 deg, under the 19.5 deg rule).
        public const double StairRiser = 0.25, StairTread = 0.75;

        // ------------------------------------------------------------------ layout, beat by beat (spec v3 section 2)

        // 2.1 Forecourt (CP0): the floor, the sill under the entry (|x| <= EntryHalf, z 0..ForecourtZ0), the king carpet picture
        // and CP0's reach box across the entry (|x| <= EntryReachHalf, y EntryReachY0..Y1, z ForecourtZ0..EntryReachZ1). The north
        // edge is open for the coin take-offs (|x -+ TowerLaneX| <= TowerTakeoffHalf) and the low path, railed elsewhere.
        public const double ForecourtX0 = HallX0, ForecourtX1 = 8, ForecourtZ0 = SouthWallZ1, ForecourtZ1 = 18;
        public const double CarpetHalf = 5, CarpetZ0 = 4, CarpetZ1 = 12;
        public const double EntryReachHalf = 14, EntryReachY0 = 0.3, EntryReachY1 = 3, EntryReachZ1 = 2.6;

        // 2.3 Low path (safe fork 1): the forecourt's west part carried on between the hall wall and a rail at LowPathX1, then
        // stair 1 up to J1's wing.
        public const double LowPathX0 = HallX0, LowPathX1 = -16, LowPathZ0 = ForecourtZ1, LowPathZ1 = 41.5;
        public const double LowPathX = (LowPathX0 + LowPathX1) / 2;   // -19, its middle line
        public const double Stair1Z0 = LowPathZ1, Stair1Z1 = 53.5;   // 16 risers, 0 -> 4

        // 2.4 J1, the merge and fork 2 (CP2): the main slab and the wing over the stair's top. Openings: the coin landings on the
        // south edge (|x -+ TowerLaneX| <= J1LandingHalf), the stair on the wing's south edge, the walkway's mouth on the north
        // edge (x WalkX0..WalkX1), the bridge's mouth on the east edge (z BridgeZ0..BridgeZ1). Crown circle picture J1Circle*.
        public const double J1X0 = -16, J1X1 = 10, J1Z0 = 48.7, J1Z1 = 58.7, WingX0 = HallX0, WingX1 = J1X0, WingZ0 = Stair1Z1, WingZ1 = J1Z1;
        public const double J1CircleX = 0, J1CircleZ = 54, J1CircleDiameter = 6;

        // 2.5 Dial walkway (risky): no rails; the dials (pictures riding the hammers' Spinner roots) beside its west edge.
        public const double WalkX0 = -3, WalkX1 = 3, WalkZ0 = J1Z1, WalkZ1 = 81.0;
        public const double DialX = WalkX0 - 1, DialDiameter = 7, DialThick = 0.8;

        // 2.6 The climb landing (CP3) and vault block V1, solid from VaultBlockBottom to Roof; the climb face is V13's.
        public const double LandingZ0 = WalkZ1, LandingZ1 = 87;
        public const double V1X0 = WalkX0 - 2, V1X1 = WalkX1 + 2, V1Z0 = LandingZ1, V1Z1 = 103, VaultBlockBottom = 3;

        // 2.7 The roof (CP4): V1's top is the apron (all of V1 to ApronZ1) and the ledge west of the cabinet (x ShelfX0..ShelfX1,
        // the roof drawers' V08), its west edge open over the pit; the apron's east edge is railed. The hop: a pit slot z
        // HopZ0..HopZ1 across V1's width, then V2 at RoofHigh with the crown chest on it; V2's north edge is the drop opening
        // (x DropX0..DropX1, a gold lip), railed east of it; its west edge is open, its east edge railed.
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
        // where it opens onto the terrace's north band; railed on its west side (the pit beside V2) and against the wall.
        public const double GalleryZ1 = 113;

        // 2.10 The terrace (CP7) in two parts (east, and west under the drop), the runout, the arch, the 4 m level and the exit.
        // Rails: the south edge (x TerraceX0..Landing2X0 at TerraceZ0), the hop slot's mouth (x TerraceX0, z HopZ0..HopZ1), the
        // west and east edges, the north edge beside the runout. V1's and V2's east faces are NoClimb walls above it. The arch:
        // piers RunoutHalf..ArchPierX1 either side, lintel ArchLintelY0..Y1, "7" on it - an opening 12 m wide and 6 m tall.
        public const double TerraceX0 = V1X1, TerraceX1 = Landing2X1, TerraceZ0 = GalleryZ1, TerraceZ1 = NorthWallZ0;
        public const double TerraceWestX0 = -16, TerraceWestZ0 = V2Z1;
        public const double BalconyX0 = TerraceWestX0, BalconyX1 = -11, BalconyZ0 = 114, BalconyZ1 = TerraceZ1;
        public const double RunoutHalf = 6, RunoutZ0 = TerraceZ1, ArchZ0 = 132.4, ArchZ1 = 133.0, ArchPierX1 = 7, ArchLintelY0 = 12,
                            ArchLintelY1 = 13.5;

        // The metres walked along each stair.
        public static double Stair1Walk => Hyp(Stair1Z1 - Stair1Z0, Gallery - Ground);   // 12.65
        public static double Stair2Walk => Hyp(Stair2Z1 - Stair2Z0, Terrace - Gallery);   // 6.32

        // ------------------------------------------------------------------ checkpoints

        // CP0..CP7 (the round makes them 400..407): the ground point of each (its respawn spot) and its trigger. Before fork 2
        // 0..2, its risky branch 3..4, its safe branch 5..6, the merge 7 (D12): the stuck-back (SteamPawnRushLink.Unstuck's
        // BackSpot) offers every checkpoint up to the pawn's own, so a safe pawn is never offered the roof. CP1 (the coins' rest)
        // is fork 1's risky branch; the low path has none (nothing there to fall from). A box size of 0 means the trigger covers the whole
        // floor the point stands on (CourseBuilder.CoverFloor: CP0 the forecourt with the entry reach box too, CP2 J1's slab and
        // wing, CP3 the landing, CP4 the apron); otherwise a CheckpointBoxTall box that size centred on the point (CP1 on both
        // rest stacks, CP5 south of the press band, CP6 north of it before the leaves, CP7 on the terrace's clear floor).
        public static readonly double[] CheckpointX =
            { 0, 0, (J1X0 + J1X1) / 2, HammerAxleX, (DropX0 + DropX1) / 2, PressX, PressX, 4 };
        public static readonly double[] CheckpointY = { Ground, TowerStep * TowerRest, Gallery, Gallery, RoofHigh, Gallery, Gallery, Terrace };
        public static readonly double[] CheckpointZ =
            { 9, 34.10, (J1Z0 + J1Z1) / 2, (LandingZ0 + LandingZ1) / 2, (V2Z0 + V2Z1) / 2, 52, 65, 117 };
        public static readonly double[] CheckpointBoxX = { 0, 8.8, 0, 0, 0, 8, 8, 28 }, CheckpointBoxZ = { 0, 4.4, 0, 0, 0, 4, 4, 6 };
        public const double CheckpointBoxTall = 3;

        // ------------------------------------------------------------------ beats

        // The twelve beats (spec 2.12), first match wins, min.y near the floor for RoundPrewarm. BeatName is the spec's key (bot
        // reports, CSV columns), BeatLabel the HUD's words ("N. place" as the other maps); the box is inclusive like SectionBeat.
        public const int BeatForecourt = 0, BeatCoins = 1, BeatLowPath = 2, BeatJ1 = 3, BeatWalkway = 4, BeatClimb = 5, BeatRoof = 6,
                         BeatCourt = 7, BeatStrip = 8, BeatStair = 9, BeatTerrace = 10, BeatRunout = 11;
        public static readonly string[] BeatName =
            { "forecourt", "coins", "lowpath", "j1", "walkway", "climb", "roof", "court", "strip", "stair", "terrace", "runout" };
        public static readonly string[] BeatLabel =
        {
            "0 앞뜰", "1 금화 더미", "1 금고 회랑", "J1 둘째 갈림", "2 체스 시계 길", "2 서랍장 벽", "2 금고 지붕",
            "2 왕관 프레스 마당", "2 파일 바꾸기 판", "2 계단", "3 테라스", "4 7랭크 아치",
        };
        public static readonly double[] BeatX0 = { -22, -4.8, -22, -22, WalkX0, WalkX0, V1X0, J1X1, StripX0 - RailThick, StripX0 - RailThick, TerraceWestX0, -6 };
        public static readonly double[] BeatY0 = { -1, -1, -1, 3, 3, 3, 7, 3, 3, 3, 5, 5 };
        public static readonly double[] BeatZ0 = { 0, 18, 18, 48.7, 58.7, 81, 87, J1Z0 - RailThick, 67, 91, 101, 121 };
        public static readonly double[] BeatX1 = { 8, 4.8, -16, J1X1, WalkX1, WalkX1, V1X1, CourtX1 + RailThick, StripX1 + RailThick, HallX1, HallX1, 6 };
        public static readonly double[] BeatY1 = { 6, 6, 8, 10, 12, 8.6, 12, 17, 10, 10, 12, 14 };
        public static readonly double[] BeatZ1 = { 18, 48.7, 53.5, 58.7, 81, 87.6, 109, 67, 91, GalleryZ1, 121, 137 };

        // The first beat holding the point, or -1.
        public static int BeatAt(double x, double y, double z)
        {
            for (int i = 0; i < BeatName.Length; i++)
                if (x >= BeatX0[i] && x <= BeatX1[i] && y >= BeatY0[i] && y <= BeatY1[i] && z >= BeatZ0[i] && z <= BeatZ1[i]) return i;
            return -1;
        }

        // ------------------------------------------------------------------ the progress path

        // P0..P24, one route for both teams (white = black): the east coin lane, J1, the walkway, the climb (a vertical leg), the
        // roof, the hop, the drop (a vertical leg), the terrace and the runout. RouteLeg[i] is the beat of the leg from Pi to Pi+1
        // (ProgressPath's "section of the leg that starts at each point"). About 161 m; the widest gap is the hop's 0.85 m.
        // P3..P9 stand on the rows' tops (TowerTop, TowerZ: the Core test holds them to it), P19..P21 on the drop opening's
        // middle line.
        public static readonly double[] RouteX =
        {
            0, 0, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX, TowerLaneX,
            HammerAxleX, HammerAxleX, HammerAxleX, HammerAxleX, HammerAxleX, ShelfX, ShelfX, ShelfX,
            (DropX0 + DropX1) / 2, (DropX0 + DropX1) / 2, (DropX0 + DropX1) / 2, 0, 0, ExitX,
        };
        public static readonly double[] RouteY =
        {
            Ground, Ground, Ground, .5, 1, 1.5, 2, 2.5, 3, 3.5, Gallery, Gallery, Gallery, Gallery, Roof, Roof, Roof, Roof,
            RoofHigh, RoofHigh, RoofHigh, Terrace, Terrace, Terrace, ExitY,
        };
        public static readonly double[] RouteZ =
        {
            0, 9, 17.6, 20.65, 25.0, 29.15, 34.10, 38.95, 42.75, 46.45, 49.3, WalkZ0, WalkZ1, ClimbStandZ, ClimbStandZ, (V1Z0 + ApronZ1) / 2,
            ShelfZ0, HopZ0, 104.3, 108.8, 109.6, 109.6, 115, ArchZ1, ExitZ,
        };
        public static readonly int[] RouteLeg =
        {
            BeatForecourt, BeatForecourt,
            BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins, BeatCoins,
            BeatJ1, BeatWalkway, BeatClimb, BeatClimb,
            BeatRoof, BeatRoof, BeatRoof, BeatRoof, BeatRoof, BeatRoof,
            BeatTerrace, BeatTerrace, BeatRunout, BeatRunout,
        };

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

        // Seconds to fall `drop` metres off an edge, and the landing's speed as the knockdown judges it (under LandingKnockdown:
        // the pawn lands on its feet).
        public static double FallSeconds(double drop) => Math.Sqrt(2 * Math.Max(0, drop) / FallGravity);

        public static double LandingImpact(double drop) => Math.Sqrt(2 * Gravity * Math.Max(0, drop));

        // The king's run (ChessPieces: Move 0.8, the slowest piece that jumps) and how far it carries onto a TowerStep higher
        // top: 2.0 m/s, 1.149 m. Every take-off edge and landing opening is sized so the king makes it from anywhere in it.
        public static double KingRunSpeed => ChessPieces.Stats(PieceKind.King).Move * RunSpeed;

        public static double KingReach => KingRunSpeed * JumpAirSeconds(TowerStep);

        // ------------------------------------------------------------------ V01 coin stacks (risky fork 1)

        // Two lanes at x +-TowerLaneX of TowerCount rows of static ridged stacks (standing up from KillY1, NoClimb, CourseFloor
        // tops) between the forecourt's edge (TowerFieldZ0) and J1 (TowerFieldZ1), one TowerStep higher per row; J1 is the
        // eighth step. The edge gap along the lane line is TowerGap everywhere; the diameters shrink after the rest (row
        // TowerRest, two stacks at x +-TowerLaneX overlapping 0.6 m, a 2.37 m neck at x 0, CP1), so the last hops are the
        // hardest. The forecourt's take-off edges are open for |x -+ TowerLaneX| <= TowerTakeoffHalf, J1's landings for
        // <= J1LandingHalf: the most off the lane line that the king's reach (KingReach) allows onto row 1 (Ø3.6) and from row
        // 7 (Ø2.8), in 0.05 m steps.
        // R841: TowerTakeoffHalf 1.0 -> 0.95 (spec v3 kept R725's 1.0): 1.0 m off the line row 1's round top lies 1.153 m from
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

        // Row k's top; J1 is the eighth step (8 x 0.5).
        public static double TowerTop(int k) => TowerStep * k;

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

        // ------------------------------------------------------------------ V02' lifting gold bars (safe fork 1)

        // Three Ø BarDiameter bars across the low path (BarLength, between bearing posts in the wall and rail lines), each lifted
        // and dropped between a low pose (top 0.45: jump it) and a high pose (bottom 1.35: run under it, a standing piece being
        // HammerBodyTop tall): low hold, rise (smoothstep), high hold, fall. Bar k runs 1.2 k s ahead of bar 1 (BarPhase), so a
        // walker meets changing states, not a green wave. The hit is live only while a bar moves: a knockdown, a push straight
        // back (-z, no lift), a per-body cooldown and a let-through so a pawn floored under a falling bar is not pinned. BarLift
        // scales the travel: 0 leaves every bar static at the low pose (spec 9's knob; the functions take it as `lift`).
        public static readonly double[] BarZ = { 20.5, 24.0, 27.5 }, BarPhase = { 0.0, 1.2, 2.4 };
        public const double BarCycle = 3.6, BarLowHold = 1.3, BarMove = 0.5, BarHighHold = 1.3, BarDiameter = 0.4, BarLength = 6.0,
                            BarLowCentre = 0.25, BarHighCentre = 1.55, BarLift = 1, BarKnockdown = 1.0, BarPush = 2.5,
                            BarCooldown = 2.0, BarLetThrough = 1.0, BarWarnSeconds = 0.8;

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

        // When to press jump at speed v, as the seconds before the hips reach a low bar's line, in [lo, hi): the feet stay over
        // its top (BarLowCentre + BarDiameter / 2) from `up` to `down` after take-off, and body and bar overlap for BarPassHalf
        // either way of the line. lo >= hi: too slow to jump it: under 2.08 m/s (the king must sprint, or run under it high).
        // At a run [0.308, 0.389), 0.08 s wide; at a sprint [0.247, 0.450).
        public static void BarJumpWindow(double v, out double lo, out double hi)
        {
            double top = BarLowCentre + BarDiameter / 2, apex = JumpApex;
            double up = (JumpUpSpeed - Math.Sqrt(JumpUpSpeed * JumpUpSpeed - 2 * RiseGravity * top)) / RiseGravity,
                   down = JumpUpSpeed / RiseGravity + Math.Sqrt(2 * (apex - top) / FallGravity);
            double half = BarPassHalf / Math.Max(v, 1e-3);
            lo = up + half;
            hi = down - half;
        }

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
        // R841: BulkheadLeg 1.3 -> 1.6 (rest 1.7 -> 1.4): on a 3 m leaf the R725 leg swung the tip at 4.71 m/s at its peak, past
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
        // the bottom. The hit (R725's): a knockdown (HammerKnockdown) from 2.5 m/s, pushed straight back at up to 3.8 m/s.
        public static readonly double[] HammerAxleZ = { 65.5, 77.5 };
        public const double HammerAxleX = (WalkX0 + WalkX1) / 2, HammerDegreesPerSecond = 60, HammerPairSeconds = 0, HammerAxleAbove = 4.4,
                            HammerInner = 2.9, HammerOuter = 4.3, HammerAlong = 2.2, HammerAcross = 6.4, HammerBodyTop = 1.2,
                            HammerBodyMargin = 0.4, HammerKnockdown = 1.0;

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

        // ------------------------------------------------------------------ V06' backward belts (safe fork 2)

        // Belt 0 is the bridge, carrying riders back toward J1 (-x) at BridgeBeltSpeed, its speed counted along +x; belt 1 is
        // the strip's emerald belt between the leaves, carrying them back (-z) at StripBeltSpeed, counted along +z. Both always
        // run, constantly, and never faster than 1.5 m/s (R518). VaultBeltSurface and VaultSlats turn to run along their belt.
        public const int BeltBridge = 0, BeltStrip = 1;
        public const double BridgeBeltSpeed = -1.0, StripBeltSpeed = -1.2;

        // m/s along the belt's own axis (+x for the bridge, +z for the strip).
        public static double BeltSpeed(int belt, double t) => belt == BeltBridge ? BridgeBeltSpeed : StripBeltSpeed;

        // The belt's length along its axis.
        public static double BeltLength(int belt) => belt == BeltBridge ? BridgeX1 - BridgeX0 : StripZ1 - StripZ0;

        // Both always run back: red.
        public static Cue BeltCue(int belt, double t) => Cue.Stop;

        // Metres a point of the belt has moved along its axis since clock 0 (closed form; the slats use it).
        public static double BeltTravel(int belt, double t) => BeltSpeed(belt, t) * t;

        // Seconds to ride `length` metres of a belt walking at v from t (0.02 s steps, at most 60): the bots' belt timing and the
        // fork 2 model. Arrival allows 1e-9 m, so rounding alone never decides the last step (R725 Core test "Royal vault clock").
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
        // off the open edge (ShelfOpenZ0..ShelfOpenZ1) into the pit and respawns at CP4.
        public static readonly double[] DrawerZ = { 92.9, 97.1, 101.3 }, DrawerPhase = { 0.0, 1.6, 3.2 };
        public const double ShelfX0 = V1X0, ShelfX1 = CabinetX0, ShelfZ0 = ApronZ1, ShelfOpenZ0 = ApronZ1, ShelfOpenZ1 = V1Z1;
        public const double ShelfX = (ShelfX0 + ShelfX1) / 2;   // -14, the ledge's middle line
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
        public const double FaceZ = V1Z0, FaceX0 = WalkX0, FaceX1 = WalkX1, FaceFoot = Gallery, FaceTop = Roof, ClimbPlate = 0.2;
        public const double ClimbFaceFrontZ = FaceZ - ClimbPlate;   // 86.8
        public const int ClimbFiles = 3;
        public const double ClimbFileWide = 2.0, ClimbBandLow = 5.5, ClimbBandHigh = 6.5, ClimbDrawerTravel = 0.35, ClimbDrawerBodyDeep = 0.6,
                            ClimbRest = 3.3, ClimbOut = 0.3, ClimbHold = 0.6, ClimbIn = 0.6, ClimbPunchPush = 2.5, ClimbPunchLift = 0.5,
                            ClimbPunchReach = 0.25, ClimbWarnSeconds = 1.0, ClimbGoSeconds = 2.2, ClimbLampY = 8.1;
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

        // ------------------------------------------------------------------ fork models

        // For the Core tests and the bots' report; not used in play. Ideal play at speed v from clock t0 over each branch's own
        // beats, as the bots' per-beat times count them: fork 1 from the forecourt's edge to J1 (the coins: the lane's take-off
        // to its landing; the low path: its mouth on its middle line to the stair's top), fork 2 from J1 to the terrace (the
        // risky branch: the walkway's mouth on its middle line to the floor under the drop; the safe one: the bridge's mouth on
        // its middle line to stair 2's top). The J1 traverse and the terrace walk to the runout lie outside them.
        // R841 (first build of these rules): at a run the safe branch comes out 1.3 s faster than the risky one, 7.4 s at a
        // sprint, where spec v3 6 wants it 3 s (Jumper) / 2 s (Sprint) slower - the climb and the device waits on the risky
        // branch do not shrink with speed; the Core test "Royal vault fork balance" prints the numbers.
        public enum Mishap { None, HammerKnockdown, DrawerSweep }

        // Eight hops at speed v, the hops costing nothing over the run.
        public static double ForkOneCoinsSeconds(double t0, double v) => (TowerFieldZ1 - TowerFieldZ0) / v;

        // Each bar crossed while it holds still (jumped low, run under high), each door through the half whose leaves stay clear
        // of a body walking that half's middle through the leaves' whole sweep (the hinge line to the parked leaves' free end),
        // stair 1 walked along its slope.
        public static double ForkOneLowSeconds(double t0, double v)
        {
            double x = LowPathX, z = LowPathZ0, t = t0;
            for (int k = 0; k < BarZ.Length; k++)
            {
                double line = BarZ[k] - BarPassHalf, cross = 2 * BarPassHalf / v;
                t += (line - z) / v;
                for (int n = 0; n < 1000 && BarStillFor(k, t) < cross; n++) t += 0.01;
                t += cross;
                z = BarZ[k] + BarPassHalf;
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

        // Into each hammer's zone at the first start that crosses it inside one clear window (the same phase: a wait in the rest
        // cell), across the landing to the file that lets a pawn up the soonest (ClimbSafeToLatch), the climb, from where it
        // stands up to the ledge's middle line, past each roof drawer at its first fully clear pass (R725's shelf rule), over the
        // hop and V2 to the drop opening's middle line, and off the edge (its fall at v). Mishaps, once each:
        //   HammerKnockdown  at hammer 1 the pawn steps in as the head comes down: knocked down (HammerKnockdown) and back on the
        //                    wait line, up again (GetUpSeconds), then ideal.
        //   DrawerSweep      at drawer 1 the pawn steps in as its reach comes: carried with the face to the end of its stroke,
        //                    off the open edge, down to the kill volume, respawned (KillRespawnSeconds) on CP4, back to the
        //                    drawer's wait line, then ideal.
        public static double ForkTwoRiskySeconds(double t0, double v, Mishap mishap = Mishap.None)
        {
            double z = WalkZ0, t = t0, zone = HammerZoneHalf;
            for (int i = 0; i < HammerAxleZ.Length; i++)
            {
                double line = HammerAxleZ[i] - zone, cross = 2 * zone / v;
                t += (line - z) / v;
                if (mishap == Mishap.HammerKnockdown && i == 0) t += HammerClearFor(0, t) + HammerKnockdown + GetUpSeconds;
                for (int n = 0; n < 1000 && HammerClearFor(i, t) < cross; n++) t += 0.01;
                t += cross;
                z = HammerAxleZ[i] + zone;
            }
            double best = double.MaxValue, fileX = HammerAxleX;
            for (int k = 0; k < ClimbFiles; k++)
            {
                double s = t + Hyp(ClimbFileX(k) - HammerAxleX, ClimbStandZ - z) / v;
                for (int n = 0; n < 1000 && !ClimbSafeToLatch(k, s, 1); n++) s += 0.01;
                if (s < best)
                {
                    best = s;
                    fileX = ClimbFileX(k);
                }
            }
            t = best + ClimbSeconds(FaceTop - FaceFoot, 1);
            double wait = DrawerZ[0] - DrawerLong / 2 - BodyHalf - 0.05;
            t += Hyp(ShelfX - fileX, wait - (FaceZ + BodyHalf)) / v;
            z = wait;
            if (mishap == Mishap.DrawerSweep)
            {
                double hit = DrawerHitPhase(0, ShelfX), u = DU(0, t);
                t += u <= hit ? hit - u : DrawerCycle - u + hit;
                t += DrawerRest + DrawerOutSeconds - hit + FallSeconds(Roof - KillY1) + KillRespawnSeconds;
                t += Hyp(ShelfX - CheckpointX[4], wait - CheckpointZ[4]) / v;
            }
            t = ShelfWalk(t, v, ref z);
            t += Hyp((DropX0 + DropX1) / 2 - ShelfX, V2Z1 - z) / v;
            return t + FallSeconds(RoofHigh - Terrace) - t0;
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

        // Over the bridge against its belt, across the court to the press's wait line on the line of the leaf row it will
        // take (the leaves' inner edge, StripRowX), the first safe start (PressSafeToCross), through the band onto the strip,
        // along it (StripWalk), across landing 2 and up stair 2 to its top - whichever row is the sooner.
        public static double ForkTwoSafeSeconds(double t0, double v)
        {
            double t = t0 + BeltRideSeconds(BeltBridge, t0, v, BeltLength(BeltBridge)), wait = PressBandZ0 - BodyHalf;
            double cross = (PressBandZ1 - PressBandZ0) / v, best = double.MaxValue;
            for (int row = 0; row < 2; row++)
            {
                double s = t + Hyp(StripRowX(row) - BridgeX1, wait - (BridgeZ0 + BridgeZ1) / 2) / v;
                for (int n = 0; n < 1000 && !PressSafeToCross(s, cross); n++) s += 0.01;
                s = StripWalk(s + (StripZ0 - wait) / v, v, row);
                best = Math.Min(best, s + (Stair2Z0 - StripZ1 + Stair2Walk) / v);
            }
            return best - t0;
        }

        // A row's walking line: the leaves' inner edge, a body clear of the belt.
        public static double StripRowX(int row) => row == 0 ? StripBeltX0 - BodyHalf : StripBeltX1 + BodyHalf;

        // From the strip's mouth on row `row` at t: along the row while it stays flat, across the belt to the other row at the
        // last moment that gets the body off before the lift (the belt carrying it back while its hips are over it), and so on
        // to the strip's end. At the mouth a row about to lift is swapped for the other along the court's edge.
        static double StripWalk(double t, double v, int row)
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
                if (left >= need) return t + need;
                double go = Math.Max(0, left - leave - 0.05);
                t += go + across;
                z += v * go + BeltSpeed(BeltStrip, t) * belt / v;
                row = 1 - row;
            }
            return t;
        }
    }
}

using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe (왕실 옷방), R967: the grey box of level design draft v0.2 (R966,
    // Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) for the late obstacle slot (slot 5's drafts, after the vault).
    // The layout the builder places by, the timing of every machine and the queries the cues, validators and bots ask,
    // worked out from numbers alone so every PC moves the wardrobe alike from the shared obstacle clock and the Core tests
    // check it without Unity. The numbers are the draft's: ArtSource/PawnRush/RoyalWardrobe/wardrobe_layout.py holds the same
    // ones for the document and its picture, and once this file exists it is the truth (the script is the draft).
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. Entry (0, 0, 0) in the middle of the 12 m
    //           threshold, exit (ExitX, ExitY, ExitZ) in the King's Door, exit yaw 0.
    //   flow    one way, shaped like an S: the doorway; three spans of silk runners fanning east (beat 1); the cutting table,
    //           the shears and the ironing board north along the east wall (beats 2, 3); a silk slide turning west and down
    //           into the robe well; two meshing robe rails that carry hanging pawns west and back up (beat 4); the Queen's
    //           round music box (beat 5); two pearl necklaces (beat 6); five wardrobe terraces, one true wardrobe of two on
    //           each (beat 7, the catch-up beat); the mirror dais and the King's Door.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (a span's
    //           stagger, an early wind-back, a small snip, the pins' order, the empty hangers, the song, the true wardrobes)
    //           comes from an integer hash of the seed and the cycle's number - still a function of the clock and the seed
    //           alone. Only the wardrobes' doors are not (a StateDrivenMover: the authority judges who climbed which).
    //   sides   -1 west, +1 east (SideWest, SideEast), as the vault's.
    public static partial class RoyalWardrobeRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        public const int SideWest = -1, SideEast = 1;

        // ------------------------------------------------------------------ frame, the hall, the pawn

        public const double Ground = 0, LowY = -SlideDrop, MidY = HemMid - IslandUnderHem, ExitX = 0, ExitY = TerraceY0 + TerraceRise * Storeys, ExitZ = 182,
                            StartX = 0, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, ClimbSpeed = 1.2, BodyHalf = 0.3;
        // The pawn (RagdollPawn, read from the code on 2026-12-01): its hips stand PawnHips over its soles, the top of its head
        // PawnTall, and a jump lifts it JumpRise. A robe's hem passes IslandUnderHem over the hat-box island: over a standing
        // pawn's head, and low enough that a jump puts its chest on the robe.
        public const double PawnHips = 0.256, PawnTall = 1.02, PawnChest = PawnHips + 0.2, JumpRise = 0.87, IslandUnderHem = 1.1;
        // The hall: wardrobe towers TowerDeep deep inside both long walls, from the well's floor to ShellTop; the south wall
        // beside the 12 m entry under a lintel (the Late corridor's lid), the north wall beside the King's Door.
        public const double HallX0 = -38, HallX1 = 38, HallZ1 = 183, TowerDeep = 3, WallThick = 0.6, ShellTop = 40, WellFloor = -20,
                            EntryHalf = 6, EntryLintelY = 7.5, SouthWallZ1 = 0.6;
        // A fall is ended by the 8 m rule (FallDistanceRespawn) from the ground tier and by this volume from the lower ones.
        public const double KillY0 = -19, KillY1 = -15, CatchY0 = -60;
        public const double RailTall = 1.2, RailThick = 0.3, SlabDeep = 1.0;

        // ------------------------------------------------------------------ the doorway

        public const double DoorwayHalf = 6, DoorwayZ1 = 5, BalconyHalf = 9, BalconyZ1 = 11;

        // ------------------------------------------------------------------ beat 1, the unrolling silk way

        // Three spans from the balcony's edge by two round bolt stands to the cutting table's corner. A span's axis runs from
        // node i to node i + 1, cut short by a stand's radius where it meets one.
        public const int SpanCount = 3;
        public static readonly double[] SilkNodeX = { 0, 4.0, 11.5, 20.5 }, SilkNodeZ = { BalconyZ1, 24.5, 39.5, 51.0 };
        public const double IslandRadius = 3.5;
        // Two runners a span, RunnerWide wide, their middles RunnerOffset either side of the axis. Each is laid in RunnerTiles
        // tiles; its bolt (the roll) is RollDiameter wound and RollBare unwound.
        public const double RunnerWide = 2.4, RunnerOffset = 1.9, RollDiameter = 1.6, RollBare = 0.6;
        public const int RunnerTiles = 10;
        // A runner's cycle: the bolt unrolls from its home end, the silk lies flat, the bolt winds it back, the bolt rests.
        // The pull lane of a span (its bolt's home is the far end) runs RunnerPullLag later than the push lane.
        public const double RunnerUnroll = 2.0, RunnerFlat = 3.2, RunnerReroll = 1.6, RunnerWound = 1.2,
                            RunnerCycle = RunnerUnroll + RunnerFlat + RunnerReroll + RunnerWound, RunnerPullLag = 2.0;
        // An early wind-back (seeded, one cycle in three): the flat time is this much shorter. The crank warns RunnerCue before
        // every wind-back.
        public const double RunnerEarly = 1.2, RunnerCue = 0.6;
        // Which lane of a span has its bolt at the near end (pushes the silk out): the west one, span by span.
        public static readonly bool[] SpanPushWest = { true, false, true };
        const int SaltStagger = 101, SaltEarly = 102;

        public static double SpanTrimFrom(int span) => span == 0 ? 0 : IslandRadius;
        public static double SpanTrimTo(int span) => span == SpanCount - 1 ? 0 : IslandRadius;

        static double SpanReach(int span)
        {
            double dx = SilkNodeX[span + 1] - SilkNodeX[span], dz = SilkNodeZ[span + 1] - SilkNodeZ[span];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        // The unit way of a span (ux east, uz north) and its yaw (degrees from +z toward +x).
        public static double SpanUx(int span) => (SilkNodeX[span + 1] - SilkNodeX[span]) / SpanReach(span);
        public static double SpanUz(int span) => (SilkNodeZ[span + 1] - SilkNodeZ[span]) / SpanReach(span);
        public static double SpanYaw(int span) => Math.Atan2(SpanUx(span), SpanUz(span)) * 180.0 / Math.PI;
        public static double SpanLength(int span) => SpanReach(span) - SpanTrimFrom(span) - SpanTrimTo(span);
        // Where a span's axis starts (its near end).
        public static double SpanFromX(int span) => SilkNodeX[span] + SpanUx(span) * SpanTrimFrom(span);
        public static double SpanFromZ(int span) => SilkNodeZ[span] + SpanUz(span) * SpanTrimFrom(span);
        // A lane's middle line starts here: the axis' start moved RunnerOffset to that side (west is the left of the way).
        public static double LaneFromX(int span, int side) => SpanFromX(span) + side * SpanUz(span) * RunnerOffset;
        public static double LaneFromZ(int span, int side) => SpanFromZ(span) - side * SpanUx(span) * RunnerOffset;

        public static bool RunnerPush(int span, int side) => SpanPushWest[span] == (side < 0);

        // A span's own stagger on the clock (0, 2, 4 or 6 s, from the seed) plus the pull lane's lag.
        public static double RunnerLag(int span, int side, int seed) =>
            (Mix(seed, SaltStagger, span) % 4) * 2.0 + (RunnerPush(span, side) ? 0 : RunnerPullLag);

        static int RunnerId(int span, int side) => span * 2 + (side < 0 ? 0 : 1);

        public static bool RunnerEarlyCycle(int span, int side, long cycle, int seed) =>
            Mix(seed, SaltEarly + RunnerId(span, side), cycle) % 3 == 0;

        // How far into its cycle a runner is, and which cycle.
        static double RunnerTau(int span, int side, double t, int seed, out long cycle)
        {
            double at = t - RunnerLag(span, side, seed), n = Math.Floor(at / RunnerCycle);
            cycle = (long)n;
            return at - n * RunnerCycle;
        }

        static double RunnerFlatOf(int span, int side, long cycle, int seed) =>
            RunnerFlat - (RunnerEarlyCycle(span, side, cycle, seed) ? RunnerEarly : 0);

        // The share of the lane the silk covers, 0..1, counted from the bolt's home end.
        public static double RunnerLaid(int span, int side, double t, int seed)
        {
            double tau = RunnerTau(span, side, t, seed, out long cycle), flat = RunnerFlatOf(span, side, cycle, seed);
            if (tau < RunnerUnroll) return tau / RunnerUnroll;
            if (tau < RunnerUnroll + flat) return 1;
            if (tau < RunnerUnroll + flat + RunnerReroll) return 1 - (tau - RunnerUnroll - flat) / RunnerReroll;
            return 0;
        }

        // Where the bolt is, metres from the lane's near end.
        public static double RunnerRollAt(int span, int side, double t, int seed)
        {
            double laid = RunnerLaid(span, side, t, seed) * SpanLength(span);
            return RunnerPush(span, side) ? laid : SpanLength(span) - laid;
        }

        // Whether tile j (0 at the near end) lies under the silk: all of it, so nobody stands where the bolt has not been.
        public static bool RunnerTileLaid(int span, int side, int tile, double t, int seed)
        {
            double laid = RunnerLaid(span, side, t, seed) * RunnerTiles;
            int need = RunnerPush(span, side) ? tile + 1 : RunnerTiles - tile;
            return laid >= need - 1e-9;
        }

        // The crank's cue: Warn in the last RunnerCue of the flat time, Stop while the bolt moves, Go while the silk lies.
        public static Cue RunnerCueAt(int span, int side, double t, int seed)
        {
            double tau = RunnerTau(span, side, t, seed, out long cycle), flat = RunnerFlatOf(span, side, cycle, seed);
            if (tau < RunnerUnroll) return Cue.Stop;
            if (tau < RunnerUnroll + flat - RunnerCue) return Cue.Go;
            if (tau < RunnerUnroll + flat) return Cue.Warn;
            if (tau < RunnerUnroll + flat + RunnerReroll) return Cue.Stop;
            return Cue.Off;
        }

        // When, in a runner's own cycle, a pawn at `speed` can step on and be across before the bolt gets to it.
        public static double BoardFrom(int span, int side) => RunnerPush(span, side) ? 0 : RunnerUnroll;
        public static double BoardUntil(int span, int side, double speed)
        {
            double cross = SpanLength(span) / speed;
            return RunnerPush(span, side) ? RunnerUnroll + RunnerFlat - cross : RunnerUnroll + RunnerFlat + RunnerReroll - cross;
        }

        // ------------------------------------------------------------------ the cutting table and beat 2, the shears

        // The table: x TableX0..TableX1, z TableZ0..TableZ1, its south-west corner cut off square to the third span
        // (from (TableX0, TableChamferZ) to (TableChamferX, TableZ0)).
        public const double TableX = 23, TableX0 = 17.66, TableX1 = 28, TableZ0 = 48.78, TableZ1 = 60.5, TableChamferX = 23.34,
                            TableChamferZ = 53.22;
        // The shears: the screw at (PivotX, PivotZ) on a round boss, two blades BladeLength long, BladeRoot wide at the screw
        // and BladeTip at the point, BladeSeam apart when shut, their tops on the ground tier.
        public const double PivotX = TableX, PivotZ = 62, BossRadius = 2.2, BladeLength = 16.5, BladeRoot = 3.0, BladeTip = 1.4,
                            BladeThick = 0.5, BladeSeam = 0.06;
        // A cycle: shut, opening (eased), held open, the snip (eased). Each blade opens ShearOpen degrees.
        public const double ShearOpen = 14, ShearShut = 2.2, ShearOpening = 1.2, ShearHeld = 1.6, ShearSnip = 1.0,
                            ShearCycle = ShearShut + ShearOpening + ShearHeld + ShearSnip;
        // The small snip (seeded, one cycle in three): while shut, the blades part ShearSmall degrees and shut again.
        public const double ShearSmall = 6, ShearSmallFrom = 0.8, ShearSmallLong = 0.6;
        // The pinch as the blades shut: whoever stands within PinchReach of the inner edges is thrown outward at PinchPush.
        public const double PinchReach = 0.7, PinchPush = 3.0, ShearCue = 0.5;
        const int SaltSnip = 201, SaltPins = 202;

        public static bool ShearSmallCycle(long cycle, int seed) => Mix(seed, SaltSnip, cycle) % 3 == 0;

        // Degrees each blade stands open.
        public static double ShearAngle(double t, int seed)
        {
            double n = Math.Floor(t / ShearCycle), tau = t - n * ShearCycle;
            if (tau < ShearShut)
            {
                if (!ShearSmallCycle((long)n, seed) || tau < ShearSmallFrom || tau >= ShearSmallFrom + ShearSmallLong) return 0;
                return ShearSmall * Math.Sin(Math.PI * (tau - ShearSmallFrom) / ShearSmallLong);
            }
            tau -= ShearShut;
            if (tau < ShearOpening) return ShearOpen * Smooth(tau / ShearOpening);
            tau -= ShearOpening;
            if (tau < ShearHeld) return ShearOpen;
            return ShearOpen * (1 - Smooth((tau - ShearHeld) / ShearSnip));
        }

        // Whether the blades are shut enough to walk their seam (under half a degree).
        public static bool ShearShutAt(double t, int seed) => ShearAngle(t, seed) < 0.5;

        // The screw's cue: Warn in the last ShearCue before the snip and before a small snip, Stop while the blades move,
        // Go while they lie shut.
        public static Cue ShearCueAt(double t, int seed)
        {
            double n = Math.Floor(t / ShearCycle), tau = t - n * ShearCycle;
            if (tau < ShearShut)
            {
                if (!ShearSmallCycle((long)n, seed)) return Cue.Go;
                if (tau < ShearSmallFrom - ShearCue) return Cue.Go;
                if (tau < ShearSmallFrom) return Cue.Warn;
                return tau < ShearSmallFrom + ShearSmallLong ? Cue.Stop : Cue.Go;
            }
            tau -= ShearShut;
            if (tau < ShearOpening) return Cue.Stop;
            tau -= ShearOpening;
            if (tau < ShearHeld - ShearCue) return Cue.Off;
            return tau < ShearHeld ? Cue.Warn : Cue.Stop;
        }

        // The pincushions either side of the blades' points: round, CushionRadius, CushionTop over the ground tier, their
        // middles CushionOffset from the table's axis at CushionZ. Five tacking pins each, at PinDx, PinDz from the middle
        // (the east cushion's; the west one's are mirrored in x).
        public const double CushionOffset = 8.65, CushionZ = 76.7, CushionRadius = 3.0, CushionTop = 0.6;
        public const int PinCount = 5;
        public static readonly double[] PinDx = { -0.4, 1.4, -1.0, -1.8, 0.9 }, PinDz = { -1.5, 0.1, 1.4, -0.3, 1.5 };
        // A round of pins every PinCycle: one after another PinStep apart, each up PinTall in PinRise, held PinHold, down in
        // PinFall. Where the round starts and which way it goes round come from the seed. A pin coming up throws whoever stands
        // on it up at PinLaunch; its bead glows PinCue before.
        public const double PinStep = 0.35, PinRise = 0.2, PinHold = 1.2, PinFall = 0.3, PinCycle = 4.2, PinTall = 1.2,
                            PinThick = 0.35, PinLaunch = 4.0, PinCue = 0.6;

        public static double CushionX(int side) => TableX + side * CushionOffset;
        public static double PinX(int side, int pin) => CushionX(side) + side * PinDx[pin];
        public static double PinZ(int pin) => CushionZ + PinDz[pin];

        // When, in its round, pin `pin` of that cushion starts to rise.
        static double PinStart(int side, int pin, long round, int seed)
        {
            uint h = Mix(seed, SaltPins + (side < 0 ? 0 : 1), round);
            int first = (int)(h % PinCount), way = (h >> 8) % 2 == 0 ? 1 : -1;
            int place = ((pin - first) * way % PinCount + PinCount) % PinCount;
            return place * PinStep;
        }

        static double PinTau(int side, int pin, double t, int seed)
        {
            double at = t - (side < 0 ? 0 : PinCycle / 2), n = Math.Floor(at / PinCycle);
            return at - n * PinCycle - PinStart(side, pin, (long)n, seed);
        }

        // How far a pin stands out of its cushion, 0..1.
        public static double PinUp(int side, int pin, double t, int seed)
        {
            double tau = PinTau(side, pin, t, seed);
            if (tau < 0) return 0;
            if (tau < PinRise) return tau / PinRise;
            if (tau < PinRise + PinHold) return 1;
            if (tau < PinRise + PinHold + PinFall) return 1 - (tau - PinRise - PinHold) / PinFall;
            return 0;
        }

        public static Cue PinCueAt(int side, int pin, double t, int seed)
        {
            double tau = PinTau(side, pin, t, seed);
            // The round before this one never reaches back here: a pin's own round ends within PinCycle - PinCue of its start.
            if (tau >= -PinCue && tau < 0) return Cue.Warn;
            if (tau >= 0 && tau < PinRise + PinHold + PinFall) return Cue.Stop;
            double next = tau - PinCycle;   // the same pin in the next round may start sooner or later: the warning is drawn then
            return next >= -PinCue && next < 0 ? Cue.Warn : Cue.Off;
        }

        // ------------------------------------------------------------------ beat 3, the ironing board

        // The south rest (the shoulders the pincushions lean on) and the board, both on the ground tier, no rails.
        public const double BoardZ0 = 79, BoardZ1 = 97, BoardHalf = 4.5, ShoulderHalf = 10.5, ShoulderZ1 = 81.5;
        // Two irons: a sole IronWide by IronLong, IronTall high. Each slides between IronZ0 and IronZ1 (its middle) in
        // IronSlide[i] (eased), dwells IronDwell[i] at either end, IronLag[i] late, and sways across the board about IronX[i].
        public const double IronWide = 2.6, IronLong = 4.0, IronTall = 2.2, IronZ0 = 84.5, IronZ1 = 90.5, IronSway = 0.9;
        public static readonly double[] IronSlide = { 1.3, 1.1 }, IronDwell = { 0.9, 1.4 }, IronLag = { 0, 1.7 }, IronX = { 20.8, 25.2 },
                                        IronSwayPeriod = { 6.6, 7.8 }, IronSwayPhase = { 0, 1.9 };
        // A hit throws along the iron's way and up. A stopped iron puffs a ring of steam SteamDelay after it stops, for
        // SteamLong: bodies within SteamRadius of its middle are pushed away at SteamPush. Its lid whistles IronCue before it
        // leaves.
        public const double IronHitAlong = 3.5, IronHitUp = 1.5, SteamRadius = 2.6, SteamPush = 3.0, SteamDelay = 0.35, SteamLong = 0.3,
                            IronCue = 0.5;
        // Two hanger bars across the board: one to dive under (its underside BarDiveClear over the board), one to hop over
        // (its top BarHopTop over the board).
        // The dive bar's underside is lower than a pawn's head and its top higher than a jump: only a dive, flat on the
        // belly, gets under it.
        public const double BarDiveZ = 93.6, BarDiveClear = 0.6, BarDiveTall = 0.6, BarHopZ = 95.4, BarHopTop = 0.5, BarThick = 0.25;

        public static double IronCycle(int i) => 2 * (IronSlide[i] + IronDwell[i]);

        // An iron's place in its cycle: the time since it last left an end, and whether it is going back south.
        static double IronTau(int i, double t, out bool back)
        {
            double half = IronSlide[i] + IronDwell[i], tau = Wrap(t - IronLag[i], 2 * half);
            back = tau >= half;
            return back ? tau - half : tau;
        }

        public static double IronZAt(int i, double t)
        {
            double tau = IronTau(i, t, out bool back), u = Smooth(Math.Min(1, tau / IronSlide[i]));
            return IronZ0 + (IronZ1 - IronZ0) * (back ? 1 - u : u);
        }

        public static double IronXAt(int i, double t) =>
            IronX[i] + IronSway * Math.Sin(2 * Math.PI * (t / IronSwayPeriod[i] % 1.0) + IronSwayPhase[i]);

        public static bool IronMoving(int i, double t) => IronTau(i, t, out _) < IronSlide[i];

        // Whether it is going north (+z) when it moves.
        public static bool IronNorth(int i, double t)
        {
            IronTau(i, t, out bool back);
            return !back;
        }

        public static bool IronSteaming(int i, double t)
        {
            double since = IronTau(i, t, out _) - IronSlide[i];
            return since >= SteamDelay && since < SteamDelay + SteamLong;
        }

        public static Cue IronCueAt(int i, double t)
        {
            double tau = IronTau(i, t, out _), stop = IronSlide[i] + IronDwell[i];
            if (tau < IronSlide[i]) return Cue.Stop;
            return tau >= stop - IronCue ? Cue.Warn : Cue.Off;
        }

        // ------------------------------------------------------------------ the silk slide and the lower landing

        // The pressed silk runs off the board's end and turns west as it falls: an arc about (SlideCX, SlideCZ), SlideRadius
        // to its middle line, SlideWide wide, from plan angle 0 (the board's end, heading north) to 90 degrees (heading west),
        // dropping SlideDrop evenly, banked SlideBank degrees inward with a lip SlideLip high on its outer edge. Steeper than
        // a pawn walks (19.5 degrees): it slides. Three button bumpers stand on it. The bank eases in over the first
        // SlideBankIn degrees of the turn and out over the last SlideBankOut; the silk is built of SlideSegments parts.
        public const double SlideCX = 13, SlideCZ = BoardZ1, SlideRadius = 10, SlideWide = 5, SlideDrop = 6.4, SlideBank = 8, SlideLip = 0.6;
        public const double SlideBankIn = 15, SlideBankOut = 22.5;
        public const int SlideSegments = 24;
        public static readonly double[] ButtonRadius = { 8.9, 11.0, 8.9 }, ButtonAngle = { 26, 50, 73 };
        public const double ButtonDiameter = 1.5, ButtonTall = 0.9;
        public const double LowX0 = 4, LowX1 = 13, LowZ0 = 103, LowZ1 = 111;

        public static double SlideLength => Math.PI / 2 * SlideRadius;
        public static double SlideSlope => Math.Atan2(SlideDrop, SlideLength) * 180.0 / Math.PI;
        // A point of the slide's middle line at plan angle `degrees` (0..90).
        public static double SlideX(double degrees, double radius) => SlideCX + radius * Math.Cos(degrees * Math.PI / 180.0);
        public static double SlideZ(double degrees, double radius) => SlideCZ + radius * Math.Sin(degrees * Math.PI / 180.0);
        public static double SlideY(double degrees) => -SlideDrop * degrees / 90.0;

        // The bank at plan angle `degrees`: none where the slide leaves the board, eased in over SlideBankIn degrees, all
        // of SlideBank through the turn and eased out over the last SlideBankOut, so both ends meet level floors edge to edge.
        public static double SlideBankAt(double degrees) =>
            SlideBank * Math.Max(0.0, Math.Min(1.0, Math.Min(degrees / SlideBankIn, (90.0 - degrees) / SlideBankOut)));

        // The height of the silk at plan angle `degrees`, `radius` from the slide's centre: the middle line's height, and
        // the bank lifts whatever lies outside it (the right of the way) and lowers what lies inside.
        public static double SlideTop(double degrees, double radius) =>
            SlideY(degrees) + (radius - SlideRadius) * Math.Tan(SlideBankAt(degrees) * Math.PI / 180.0);

        // ------------------------------------------------------------------ beat 4, the robe rails

        // Two round rails RailRadius about (Rail1X, RailZ) and (Rail2X, RailZ), RailGap apart where they meet. RobeCount robes
        // a rail, RobeWide by RobeTall, one turn in RailTurn. Rail 1's robes go east -> north -> west (plan angle rising from
        // 0), rail 2's east -> south -> west (falling from 0): where the rails meet both go south, side by side.
        public const double RailRadius = 6, Rail1X = -0.5, Rail2X = -13.5, RailZ = 107, RailTurn = 13.0, RobeWide = 1.6, RobeTall = 3.2,
                            RobeThick = 0.3;
        public const int RobeCount = 8;
        // A robe's hem: HemLow over the lower landing, HemMid at the hand-over, HemHigh over the west landing.
        public const double HemLow = LowY + 0.5, HemMid = -2.7, HemHigh = 0.5;
        // The low brush (rail 1's north point) sweeps the lowest Brush1Band of a robe. The travelling brush (rail 2's south
        // point) is a head Brush2Band tall that dwells Brush2Dwell at the hem and Brush2Travel up and moves between in the rest of
        // Brush2Cycle. A covered way on each rail's home half scrapes riders off.
        public const double Brush1Band = 1.7, Brush2Band = 2.75, Brush2Travel = 1.7, Brush2Cycle = 6.0, Brush2Dwell = 2.0, BrushWide = 2.6;
        // A robe is climbed on its outer face only (its inner face is lined), and its top carries on ShelfIn toward the
        // rail's middle as the hanger's shelf: whoever climbs over the top stands there and rides (a wall with nothing to
        // stand on at its top drops whoever climbs past it). So the travelling brush is a tall head: down, it leaves only the
        // shelf free; Brush2Travel up, it leaves the lowest Brush2Travel of the robe free and sweeps the shelf.
        public const double ShelfIn = 0.7, ShelfThick = 0.1, ShelfSweep = PawnTall + 0.3;
        public const double Scraper1Angle = 265, Scraper2Angle = 90;
        // Where the brushes stand (plan angles of their rails) and the box they are judged in: BrushWide along the rail,
        // BrushReach either side of its line (a pawn on either face of a robe), as tall as the band. A cover takes the whole
        // robe, ScraperLong along the rail. Whoever has a part in the box lets go and is nudged BrushPush outward.
        public const double Brush1Angle = 90, Brush2Angle = -90, BrushReach = 1.1, BrushPush = 1.5, ScraperLong = 1.6;
        // The rail's bar runs RailRise over the robes' tops: over the head of a pawn that stands on a shelf.
        public const double RailRise = 1.55;
        // The hat-box island under the hand-over, and the west landing (its east part runs under rail 2's west point).
        public const double MidX0 = -10, MidX1 = -4, MidZ0 = 102.5, MidZ1 = 108.5;
        public const double WestX0 = -29, WestX1 = -20.5, WestZ0 = 102.5, WestZ1 = 112, WestTongueX1 = -17.5, WestTongueZ0 = 105.8;
        public const double KeyBridgeX0 = -24, KeyBridgeX1 = -21, KeyBridgeZ1 = 114.4;
        const int SaltHangers = 301;

        public static double RailX(int rail) => rail == 1 ? Rail1X : Rail2X;
        // A point of a rail's line at plan angle `degrees`.
        public static double RailPointX(int rail, double degrees) => RailX(rail) + RailRadius * Math.Cos(degrees * Math.PI / 180.0);
        public static double RailPointZ(double degrees) => RailZ + RailRadius * Math.Sin(degrees * Math.PI / 180.0);
        // The brush of a rail: its plan angle and the bottom of its band over the hem there at `t`.
        public static double BrushAngle(int rail) => rail == 1 ? Brush1Angle : Brush2Angle;
        public static double BrushBand(int rail) => rail == 1 ? Brush1Band : Brush2Band;
        public static double BrushBottom(int rail, double t) => rail == 1 ? 0 : Brush2Bottom(t);
        public static double ScraperAngle(int rail) => rail == 1 ? Scraper1Angle : Scraper2Angle;

        // The height of a robe's hem at plan angle `degrees` of its rail.
        public static double Hem(int rail, double degrees)
        {
            if (rail == 1)
            {
                double a = Wrap(degrees, 360);
                if (a <= 10 || a >= 325) return HemLow;
                if (a <= 180) return HemLow + (HemMid - HemLow) * (a - 10) / 170;
                if (a <= 200) return HemMid;
                return HemMid + (HemLow - HemMid) * (a - 200) / 125;
            }
            double b = Wrap(-degrees, 360);
            if (b <= 180) return HemMid + (HemHigh - HemMid) * b / 180;
            if (b <= 225) return HemHigh;
            if (b <= 340) return HemHigh + (HemMid - HemHigh) * (b - 225) / 115;
            return HemMid;
        }

        // The plan angle of robe k of a rail (degrees, kept small: wrapped before it leaves double).
        public static double RobeAngle(int rail, int k, double t)
        {
            double a = Wrap(360.0 * (k / (double)RobeCount + t / RailTurn % 1.0), 360);
            return rail == 1 ? a : -a;
        }

        // Two hangers of a rail carry no robe, by the seed.
        public static bool RobeEmpty(int rail, int k, int seed)
        {
            int first = (int)(Mix(seed, SaltHangers, rail) % RobeCount);
            return k == first || k == (first + RobeCount / 2) % RobeCount;
        }

        // The bottom of the travelling brush's band, metres above the hem.
        public static double Brush2Bottom(double t)
        {
            double move = (Brush2Cycle - 2 * Brush2Dwell) / 2, tau = Wrap(t, Brush2Cycle), top = Brush2Travel;
            if (tau < Brush2Dwell) return 0;
            if (tau < Brush2Dwell + move) return top * Smooth((tau - Brush2Dwell) / move);
            if (tau < 2 * Brush2Dwell + move) return top;
            return top * (1 - Smooth((tau - 2 * Brush2Dwell - move) / move));
        }

        // ------------------------------------------------------------------ beat 5, the Queen's music box

        // A round box MusicRadius about (MusicX, MusicZ). The pin drum stands in its middle; eleven teeth lie on its west
        // half like a fan, their roots at ToothRoot in the rim, their tips at ToothTip by the drum, ToothPitch degrees apart
        // with ToothGap between; fixed sills at the south and north gates. The east half is the spring barrel (no way).
        public const double MusicX = -22.5, MusicZ = 126, MusicRadius = 12, ToothRoot = 10, ToothTip = 3, DrumRadius = 2, DrumTall = 3,
                            ToothPitch = 15, ToothGap = 0.25, ToothThick = 0.3, WalkRadius = 6.5, MusicPit = 4, RimTall = 2, BarrelTall = 2.5;
        public const int TeethCount = 11, SongCount = 4;
        // The drum turns once in DrumTurn, against the pawns. A pin plucks the tooth it passes: the tip springs PluckRise in
        // PluckUp and rings for PluckRing; whoever stands on the tooth is thrown up, PluckSpeed at the tip and nothing at the
        // root. The song is one of four sets of gaps between four pins (degrees).
        public const double DrumTurn = 12.0, PluckUp = 0.12, PluckRing = 0.6, PluckRise = 0.5, PluckSpeed = 6.0, NoteCue = 0.5;
        // A pawn whose soles are PluckClear or more over a tooth when it is plucked is not thrown: it jumped the wave.
        public const double PluckClear = 0.3;
        public static readonly int[][] Songs =
        {
            new[] { 60, 90, 75, 135 }, new[] { 45, 120, 60, 135 }, new[] { 75, 75, 120, 90 }, new[] { 50, 100, 70, 140 },
        };
        // Three dancers on the rim's rail at DancerRadius, one turn in DancerTurn, against the pawns; a skirt DancerSkirt wide
        // pushes inward at SkirtPush.
        public const int DancerCount = 3;
        public const double DancerRadius = 8.6, DancerSkirt = 1.5, DancerTurn = 30.0, SkirtPush = 3.0;
        const int SaltSong = 401;

        public static int Song(int seed) => (int)(Mix(seed, SaltSong, 0) % SongCount);
        // Tooth k's middle line, plan degrees (the south sill is at -90, the north one at -270).
        public static double ToothAngle(int k) => -105.0 - ToothPitch * k;
        public static double ToothWidth(double radius) => radius * ToothPitch * Math.PI / 180.0 - ToothGap;

        // Pin p's plan angle: the drum turns the way the angle rises (the pawns go the way it falls).
        public static double DrumPinAngle(int song, int pin, double t)
        {
            double a = 0;
            for (int i = 0; i < pin; i++) a += Songs[song][i];
            return Wrap(a + 360.0 * (t / DrumTurn % 1.0), 360);
        }

        // Seconds since tooth k was last plucked.
        public static double SincePluck(int song, int k, double t)
        {
            double tooth = Wrap(ToothAngle(k), 360), best = DrumTurn;
            for (int p = 0; p < Songs[song].Length; p++)
            {
                double behind = Wrap(DrumPinAngle(song, p, t) - tooth, 360);
                best = Math.Min(best, behind / 360.0 * DrumTurn);
            }
            return best;
        }

        // How far the tip of tooth k stands up, 0..1: up in PluckUp, then ringing down.
        public static double ToothLift(int song, int k, double t)
        {
            double since = SincePluck(song, k, t);
            if (since < PluckUp) return since / PluckUp;
            if (since < PluckUp + PluckRing)
            {
                double u = (since - PluckUp) / PluckRing;
                return (1 - u) * Math.Cos(u * Math.PI * 5) * 0.5 + (1 - u) * 0.5;
            }
            return 0;
        }

        public static double DancerAngle(int dancer, double t) => Wrap(360.0 * (dancer / (double)DancerCount + t / DancerTurn % 1.0), 360);

        // Seconds until tooth k is plucked next.
        public static double UntilPluck(int song, int k, double t)
        {
            double tooth = Wrap(ToothAngle(k), 360), best = DrumTurn;
            for (int p = 0; p < Songs[song].Length; p++)
            {
                double ahead = Wrap(tooth - DrumPinAngle(song, p, t), 360);
                best = Math.Min(best, ahead / 360.0 * DrumTurn);
            }
            return best;
        }

        // The note light at a tooth's tip: red while the tooth rings, blinking NoteCue before its pluck.
        public static Cue ToothCueAt(int song, int k, double t)
        {
            if (SincePluck(song, k, t) < PluckUp + PluckRing) return Cue.Stop;
            return UntilPluck(song, k, t) < NoteCue ? Cue.Warn : Cue.Off;
        }

        // How fast a pluck throws whoever stands `radius` from the box's middle: PluckSpeed at the tips, nothing at the roots.
        public static double PluckSpeedAt(double radius) =>
            PluckSpeed * Math.Max(0.0, Math.Min(1.0, (ToothRoot - radius) / (ToothRoot - ToothTip)));
        // How far a tooth pitches up about its root when its tip stands PluckRise up (degrees).
        public static double ToothPitchUp => Math.Asin(PluckRise / (ToothRoot - ToothTip)) * 180.0 / Math.PI;
        // The spring barrel in the east half, clear of the dancers' ring.
        public const double BarrelX = MusicX + 4.6, BarrelRadius = 2.4;

        // ------------------------------------------------------------------ beat 6, the pearl necklaces

        // The clasp landing north of the music box, and two strings from it to the lowest terrace: NeckOffset either side of
        // the line (NeckFromX, NeckFromZ) -> (NeckToX, NeckToZ), bowed NeckBow apart in the middle, rising NeckRise and sagging
        // NeckSag. Pearls PearlDiameter across with tops cut flat PearlFlat across, PearlPitch apart in a cluster.
        public const double ClaspX0 = -24.5, ClaspX1 = -14, ClaspZ0 = 138, ClaspZ1 = 143;
        public const double NeckFromX = -16, NeckFromZ = 141.5, NeckToX = -9, NeckToZ = 156.5, NeckOffset = 1.3, NeckBow = 0.8, NeckRise = 1.5,
                            NeckSag = 0.5, PearlDiameter = 1.6, PearlFlat = 1.0, PearlPitch = 1.05, NeckSway = 0.7;
        // West: clusters of three flowing toward the pawn. East: clusters of two flowing the pawn's way.
        public static readonly int[] ClusterPearls = { 3, 2 };
        public static readonly double[] ClusterGap = { 1.3, 2.2 }, NeckFlow = { -1.0, 1.6 }, NeckSwayPeriod = { 5.6, 6.4 };

        public static double NeckLength
        {
            get
            {
                double dx = NeckToX - NeckFromX, dz = NeckToZ - NeckFromZ;
                return Math.Sqrt(dx * dx + dz * dz);
            }
        }

        // 0 the west string, 1 the east one.
        public static double ClusterFoot(int neck) => (ClusterPearls[neck] - 1) * PearlPitch + PearlFlat;
        public static double ClusterPitch(int neck) => ClusterFoot(neck) + ClusterGap[neck];
        // Where the first cluster's near end is at `t`, metres along the string (others follow every ClusterPitch).
        public static double ClusterOffset(int neck, double t) => Wrap(NeckFlow[neck] * t, ClusterPitch(neck));
        public static double NeckHeight(double u) => NeckRise * u - 4 * NeckSag * u * (1 - u);

        // The pearls ride an endless loop of ClusterCount clusters; a pearl is on its string while its middle is between
        // NeckOn and NeckOff metres along it (clear of the clasp landing at one end and of the terraces' floors at the other:
        // the maids thread them on and take them off there). The rest of the loop it is put away.
        public const int ClusterCount = 4;
        public static readonly double[] NeckOn = { 2.0, 3.05 }, NeckOff = { 12.9, 14.55 };
        // The clasp rest the west string ends on: a step ClaspRestDrop under the lowest gallery, west of it.
        public const double ClaspRestDrop = 0.5, ClaspRestWide = 3.4;

        public static double NeckLoop(int neck) => ClusterCount * ClusterPitch(neck);
        // The middle of pearl `pearl` of cluster `cluster` at `t`, metres along the loop (0 .. NeckLoop).
        public static double PearlAlong(int neck, int cluster, int pearl, double t) =>
            Wrap(NeckFlow[neck] * t + cluster * ClusterPitch(neck) + PearlFlat / 2 + pearl * PearlPitch, NeckLoop(neck));
        public static bool PearlOn(int neck, double along) => along >= NeckOn[neck] && along <= NeckOff[neck];
        // How far a string hangs to the east of the middle line at `along` (the west one is negative): its side of the
        // line, bowed apart in the middle, swaying.
        public static double NeckAside(int neck, double along, double t)
        {
            double u = along / NeckLength, bow = Math.Sin(Math.PI * Math.Max(0.0, Math.Min(1.0, u)));
            return (neck == 0 ? -1 : 1) * (NeckOffset + NeckBow * bow) + NeckSway * bow * Math.Sin(2 * Math.PI * (t / NeckSwayPeriod[neck] % 1.0));
        }
        // Where the flat top of a pearl `along` its string is at `t`.
        public static double PearlX(int neck, double along, double t) =>
            NeckFromX + (NeckToX - NeckFromX) * along / NeckLength + (NeckToZ - NeckFromZ) / NeckLength * NeckAside(neck, along, t);
        public static double PearlZ(int neck, double along, double t) =>
            NeckFromZ + (NeckToZ - NeckFromZ) * along / NeckLength - (NeckToX - NeckFromX) / NeckLength * NeckAside(neck, along, t);
        public static double PearlTop(double along) => NeckHeight(along / NeckLength);
        // The flat lies this far over a pearl's middle.
        public static double PearlFlatRise => Math.Sqrt(PearlDiameter * PearlDiameter - PearlFlat * PearlFlat) / 2;

        // ------------------------------------------------------------------ beat 7, the wardrobe terraces and the King's Door

        // Storeys terraces TerraceRise high and TerraceDeep deep, x -TerraceHalf..TerraceHalf, the lowest gallery at TerraceY0
        // from TerraceZ0. Gallery k + 1 is the roof of storey k's two wardrobes (WardrobeWide, their middles at +-DoorX):
        // each is open to the gallery in front and WardrobeIn deep, a ladder LadderWide wide on its back wall, and over the
        // ladder a roof door LadderWide by HatchDeep in the gallery above (RoofThick thick), so whoever climbs the ladder
        // comes up onto the back of that gallery. One of the two on a storey is true (by the seed): a pawn JudgeAt up its
        // ladder opens its roof door, and the door stays open. The other is false: its hat boxes come down - whoever is in
        // it lets go and is thrown out of the doorway at SpillPush, down for SpillDown - and fill it for the rest of the round.
        public const double TerraceHalf = 9, TerraceZ0 = 155, TerraceDeep = 3, TerraceRise = 2.4, TerraceY0 = 1.5, DoorX = 3.5,
                            WardrobeWide = 4.4, WardrobeIn = 2.1, HatchDeep = 1.0, RoofThick = 0.2, LadderWide = 2.4, LadderThick = 0.12,
                            JudgeAt = 2.0, SpillPush = 3.0, SpillDown = 1.2;
        public const int Storeys = 5;
        // A judged wardrobe: its roof door swings up LidOpen degrees in LidSeconds (true), or its pile comes forward
        // WardrobeIn in PileSeconds from PileDelay after (false: at SpillPush, the thrown pawns' own speed).
        public const double LidSeconds = 0.3, LidOpen = 100, PileDelay = 0.15, PileSeconds = WardrobeIn / SpillPush;
        // The host sends a wardrobe's state in four bits: 0 untouched, else 1 + the tenths of a second since it was judged,
        // DoorSettled once nothing moves any more.
        public const int DoorSettled = 15;
        // A rolling garment rack runs each gallery's front strip (RackStrip deep), from RackPocket short of one end to the
        // other end and back: the pocket is where pawns come onto the lowest gallery from the pearls. It strikes along its
        // way at RackHit and lifts RackLift.
        public const double RackCycle = 9.0, RackSpeed = 5.0, RackStrip = 1.0, RackPocket = 3.0, RackLong = 1.6, RackTall = 1.3, RackHit = 4.5,
                            RackLift = 1.2;
        // The mirror dais on the top tier and the King's Door in the north wall.
        public const double DaisZ1 = 181, DaisHalf = 7, DoorWide = 9, DoorTall = 12;
        const int SaltDoors = 701;

        public static double GalleryY(int k) => TerraceY0 + TerraceRise * k;
        public static double GalleryZ0(int k) => TerraceZ0 + TerraceDeep * k;
        public static double GalleryZ1(int k) => TerraceZ0 + TerraceDeep * (k + 1);
        // Whether storey k's true wardrobe is the west one.
        public static bool TrueWest(int storey, int seed) => Mix(seed, SaltDoors, storey) % 2 == 0;

        // Where a gallery's rack is: on the even galleries it leaves the west end a pocket, on the odd ones the east end.
        public static double RackX(int gallery, double t)
        {
            double from = -(TerraceHalf - RackPocket), run = TerraceHalf - 1 - from, leg = run / RackSpeed, dwell = RackCycle / 2 - leg;
            double tau = Wrap(t + 2.3 * gallery, RackCycle);
            double u = tau < leg ? tau / leg : tau < leg + dwell ? 1 : tau < 2 * leg + dwell ? 1 - (tau - leg - dwell) / leg : 0;
            return (gallery % 2 == 0 ? 1 : -1) * (from + run * u);
        }

        // Where storey k's wardrobes open (their fronts' z) and a wardrobe's two sides (x, the nearer to the middle first).
        public static double StoreyFrontZ(int storey) => GalleryZ1(storey);
        public static double WardrobeX0(int side) => side * (DoorX - WardrobeWide / 2);
        public static double WardrobeX1(int side) => side * (DoorX + WardrobeWide / 2);

        public static int DoorCode(double secondsSince) => secondsSince < 0 ? 0 : (int)Math.Min(DoorSettled, 1 + Math.Floor(secondsSince * 10));
        // Seconds since a wardrobe was judged as its code says (-1: untouched).
        public static double DoorSince(int code) => code <= 0 ? -1 : (code - 1) / 10.0;
        // How far a judged wardrobe's roof door has swung open, and how far its pile has come forward (0..1).
        public static double LidShare(double since) => since < 0 ? 0 : Smooth(since / LidSeconds);
        public static double PileShare(double since) => since < PileDelay ? 0 : Math.Min(1.0, (since - PileDelay) / PileSeconds);

        // ------------------------------------------------------------------ the beats (HUD and CSV), first match wins

        public const int BeatDoorway = 0, BeatTable = 1, BeatSilk = 2, BeatShears = 3, BeatBoard = 4, BeatSlide = 5, BeatRails = 6,
                         BeatWest = 7, BeatMusic = 8, BeatClasp = 9, BeatTerraces = 10, BeatPearls = 11, BeatDoor = 12;
        public static readonly string[] BeatLabel =
        {
            "문간", "재단대", "① 펼쳐지는 비단 길", "② 재단 가위", "③ 다림판", "비단 미끄럼", "④ 예복 걸이", "서쪽 승강장", "⑤ 오르골",
            "걸쇠 단", "⑦ 옷장 속으로", "⑥ 진주 목걸이", "왕의 문",
        };
        public static readonly double[] BeatX0 = { -9.5, 17.5, -14, 10, 12, 3.5, -21, -29.5, -35, -25, -13, -19, -9.5 },
                                        BeatX1 = { 9.5, 28.2, 24, 36, 34, 27, 3.5, -17, -10, -13.5, 9.5, -7, 9.5 },
                                        BeatY0 = { -3, -3, -3, -3, -3, -9, -9, -3, -6, -3, 0, -3, 12 },
                                        BeatY1 = { 6, 6, 6, 6, 6, 3, 6, 6, 8, 6, 12.9, 6, 30 },
                                        BeatZ0 = { -1, 48.7, 11, 60.5, 79, 97, 99, 102, 114, 138, 155, 143, 170 },
                                        BeatZ1 = { 11, 60.5, 51.5, 79, 97, 111.5, 114, 114, 138, 143, 173, 158, 183 };

        // ------------------------------------------------------------------ maths

        public static double Wrap(double t, double p)
        {
            double r = t % p;
            return r < 0 ? r + p : r;
        }

        public static double Smooth(double u)
        {
            if (u <= 0) return 0;
            if (u >= 1) return 1;
            return u * u * (3 - 2 * u);
        }

        // The round's seed, a part's own number and a cycle's number into one well-mixed number.
        static uint Mix(int seed, int salt, long n) =>
            SeededSchedule.Hash(SeededSchedule.Hash(seed, salt), unchecked((uint)n) ^ unchecked((uint)(n >> 32)) * 0x9E3779B1u);
    }
}

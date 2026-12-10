using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe (왕실 옷방): the grey box of level design draft v0.2 (R966,
    // Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) for the late obstacle slot (slot 5's drafts, after the vault),
    // built R967-R969, laid out anew in R1027-R1028 and restructured by the user's plan of 12-10 (R1055, design §27):
    //   high road   the doorway -> ① into the wardrobe (three storeys of wardrobes, the first course) -> ② the pearl necklace
    //               way (two widened ways of fixed pearls that shake when someone lands; the tailor's shears float between
    //               them and, held open, carry pawns across to the other way) -> the clasp platform -> the slide -> the merge
    //               -> ④ the turning robe rails -> the gate.
    //   low road    a fall from the pearls (or the shears) lands on ③ the ironing floor: a giant dress spread on the floor,
    //               crumpled in ridges, that four roaming irons press flat for a while; its west end opens onto the merge.
    // Gone since R1055: the cutting table, the cushions, the shears' boss and post, the music box, the north landing and its
    // stair, the mirror dais and the King's Door, and the robe well's pit (its rules, builders and checks are in the
    // commits up to R1028, 455a1775).
    // The layout the builder places by, the timing of every machine and the queries the cues, validators and bots ask,
    // worked out from numbers alone so every PC moves the wardrobe alike from the shared obstacle clock and the Core tests
    // check it without Unity. This file is the truth.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. The entry is (EntryX, 0, 0) in the middle
    //           of the 12 m threshold; the exit (ExitX, ExitY, ExitZ) in the gate, exit yaw 0. The hall is x -HallHalf ..
    //           HallHalf as far as NorthZ0, and reaches west to HallWestX north of it (the robe rails and the west landing).
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (the true
    //           wardrobes, the empty hangers) comes from an integer hash of the seed and the part's own number. Two things
    //           are not functions of the clock (StateDrivenMover): the wardrobes' doors (the authority judges who climbs
    //           which) and the pearls' shaking (the authority sees who lands where, PearlLanding).
    //   sides   -1 west, +1 east (SideWest, SideEast), as the vault's.
    // The pearl way's shaking is RoyalWardrobeRules.Pearls.cs; the way, the checkpoints and the beats are .Route.cs.
    public static partial class RoyalWardrobeRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        public const int SideWest = -1, SideEast = 1;

        // ------------------------------------------------------------------ frame, the hall, the pawn

        public const double Ground = 0, EntryX = 0, StartX = EntryX, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, ClimbSpeed = 1.2, BodyHalf = 0.3;
        // The pawn (RagdollPawn, read from the code on 2026-12-01): its hips stand PawnHips over its soles, the top of its head
        // PawnTall, and a jump lifts it JumpRise. A robe's hem passes IslandUnderHem over the hat-box island: over a standing
        // pawn's head, and low enough that a jump puts its chest on the robe.
        public const double PawnHips = 0.256, PawnTall = 1.02, PawnChest = PawnHips + 0.2, JumpRise = 0.87, IslandUnderHem = 1.1;
        // The longest leap a pawn makes on the level: a sprint jump and a dive as early as a dive counts as one (DiveEarliest
        // after take-off: RagdollPawn's coyote time still counts the first 0.12 s as the floor), measured at its chest. And
        // the plain sprint jump, at the hips.
        public const double DiveEarliest = 0.12;
        public static double LongestLeap => RoyalVaultRules.JumpDiveReach(0, SprintSpeed, DiveEarliest) + RoyalVaultRules.DiveChest;
        public static double SprintLeap => RoyalVaultRules.JumpReach(0, SprintSpeed);
        // FallDistanceRespawn's maxDrop: a pawn whose hips fall this far under the last floor it stood on is sent back to its
        // checkpoint. Every fall the way means (the pearls and the shears onto the dress) is shorter, so it lands.
        public const double FallRespawn = 8;
        // The hall: the south part (the doorway, the terraces, the dress under the pearl ways) HallHalf either side of the
        // middle line as far as NorthZ0; north of it the hall reaches west to HallWestX (the robe rails, the west landing) and
        // ends at HallZ1, the north wall with the gate. The south wall stands beside the 12 m entry under its lintel.
        public const double HallHalf = 15, NorthZ0 = 56, HallWestX = -52, NorthX1 = 4, HallZ1 = 74, WallThick = 0.6, ShellTop = 30, EntryHalf = 6,
                            EntryLintelY = 7.5;
        // Nothing here falls far: the floors of the dress and of the merge lie under every way. A volume far below catches
        // whatever gets through them.
        public const double CatchY0 = -40, CatchY1 = -30;
        public const double RailTall = 1.2, RailThick = 0.3, SlabDeep = 1.0;

        // ------------------------------------------------------------------ the doorway

        public const double DoorwayHalf = 6, DoorwayZ1 = TerraceZ0;

        // ------------------------------------------------------------------ ① into the wardrobe (the first course)

        // Storeys terraces TerraceRise high and TerraceDeep deep across the whole hall, the lowest gallery level with the doorway
        // from TerraceZ0. Gallery k + 1 is the roof of storey k's wardrobes (WardrobeCount[k] of them, WardrobeWide, their
        // middles at WardrobeX[k]): each is open to the gallery in front and WardrobeIn deep, a ladder LadderWide wide on its
        // back wall, and over the ladder a roof door LadderWide by HatchDeep in the gallery above (RoofThick thick), so
        // whoever climbs the ladder comes up onto the back of that gallery. TrueCount[k] of a storey's wardrobes are true (the
        // round's seed chooses which, for the whole round). Whoever is JudgeAt up a ladder:
        //   true    its roof door swings up (LidSeconds) and stays up while anyone is in the wardrobe or climbing out, and
        //           HoldOpen after; then it swings shut - back as it was.
        //   false   its hat boxes come down: whoever is in it lets go and is thrown out of the doorway at SpillPush, down for
        //           SpillDown; the pile fills the wardrobe to its doorway, stays PileHold and goes back (PileReturn) - and
        //           the wardrobe is as it was, still false.
        // The top gallery (GalleryY(Storeys)) is where the pearl ways start: the view over the whole room.
        public const double TerraceHalf = HallHalf, TerraceZ0 = 5, TerraceDeep = 3, TerraceRise = 2.4, TerraceY0 = Ground,
                            WardrobeWide = 4.4, WardrobeIn = 2.1, HatchDeep = 1.0, RoofThick = 0.2, LadderWide = 2.4, LadderThick = 0.12,
                            JudgeAt = 2.0, SpillPush = 3.0, SpillDown = 1.2;
        public const int Storeys = 3;
        public static readonly int[] WardrobeCount = { 4, 3, 2 }, TrueCount = { 2, 1, 1 };
        public static readonly double[][] WardrobeX = { new[] { -10.5, -3.5, 3.5, 10.5 }, new[] { -7.0, 0.0, 7.0 }, new[] { -3.5, 3.5 } };
        // A true roof door swings LidOpen degrees in LidSeconds (and shut again as fast). A false wardrobe's pile comes forward
        // WardrobeIn in PileSeconds from PileDelay after (at SpillPush, the thrown pawns' own speed), stays PileHold and goes
        // back in PileReturn: SpillCycle after the spill the wardrobe can be judged again.
        public const double LidSeconds = 0.3, LidOpen = 100, HoldOpen = 1.5, PileDelay = 0.15, PileSeconds = WardrobeIn / SpillPush, PileHold = 2.0,
                            PileReturn = 1.0, SpillCycle = PileDelay + PileSeconds + PileHold + PileReturn;
        // A wardrobe's state, as the host sends it in one byte: its phase in the two high bits and the tenths of a second
        // since that phase began in the six low ones (DoorTenthsCap: and longer). A false wardrobe is only ever at rest or
        // spilled (DoorOpen).
        public const int DoorRest = 0, DoorOpen = 1, DoorClosing = 2, DoorTenthsCap = 63;
        // A rolling garment rack runs the front strip (RackStrip deep) of each gallery under a storey, from RackPocket short of
        // one end to the other end and back. It strikes along its way at RackHit and lifts RackLift.
        public const double RackCycle = 12.0, RackSpeed = 5.0, RackStrip = 1.0, RackPocket = 3.0, RackLong = 1.6, RackTall = 1.3, RackHit = 4.5,
                            RackLift = 1.2;
        const int SaltDoors = 701;

        public static double GalleryY(int k) => TerraceY0 + TerraceRise * k;
        public static double GalleryZ0(int k) => TerraceZ0 + TerraceDeep * k;
        public static double GalleryZ1(int k) => TerraceZ0 + TerraceDeep * (k + 1);
        // Where storey k's wardrobes open (their fronts' z).
        public static double StoreyFrontZ(int storey) => GalleryZ1(storey);
        // The top gallery, where the pearl ways start.
        public const double TopY = TerraceY0 + TerraceRise * Storeys, TopZ0 = TerraceZ0 + TerraceDeep * Storeys, TopZ1 = TopZ0 + TerraceDeep;

        // The wardrobes counted through the storeys, the lowest first, west to east: index <-> (storey, slot).
        public static int WardrobeTotal
        {
            get
            {
                int n = 0;
                foreach (int c in WardrobeCount) n += c;
                return n;
            }
        }

        public static int WardrobeIndex(int storey, int slot)
        {
            int n = 0;
            for (int k = 0; k < storey; k++) n += WardrobeCount[k];
            return n + slot;
        }

        public static int WardrobeStorey(int index)
        {
            for (int k = 0; k < Storeys; k++)
            {
                if (index < WardrobeCount[k]) return k;
                index -= WardrobeCount[k];
            }
            return -1;
        }

        public static int WardrobeSlot(int index) => index - WardrobeIndex(WardrobeStorey(index), 0);

        // A wardrobe's two sides (x, west then east).
        public static double WardrobeX0(int storey, int slot) => WardrobeX[storey][slot] - WardrobeWide / 2;
        public static double WardrobeX1(int storey, int slot) => WardrobeX[storey][slot] + WardrobeWide / 2;

        // Whether wardrobe `slot` of a storey is true this round: the seed ranks the storey's wardrobes and the first
        // TrueCount of them are.
        public static bool TrueWardrobe(int storey, int slot, int seed)
        {
            uint own = Mix(seed, SaltDoors, storey * 16 + slot);
            int rank = 0;
            for (int other = 0; other < WardrobeCount[storey]; other++)
            {
                if (other == slot) continue;
                uint theirs = Mix(seed, SaltDoors, storey * 16 + other);
                if (theirs < own || (theirs == own && other < slot)) rank++;
            }
            return rank < TrueCount[storey];
        }

        // How far a true wardrobe's roof door stands open (0..1) `since` seconds into a phase; and the time into the open
        // phase that gives a share (a door that opens again while it swings shut goes on from where it is).
        public static double LidShare(int phase, double since)
        {
            if (phase == DoorOpen) return Math.Max(0.0, Math.Min(1.0, since / LidSeconds));
            if (phase == DoorClosing) return Math.Max(0.0, Math.Min(1.0, 1 - since / LidSeconds));
            return 0;
        }

        public static double LidReopenSince(double share) => Math.Max(0.0, Math.Min(1.0, share)) * LidSeconds;

        // How far a false wardrobe's pile has come forward (0..1, 1: to the doorway) `since` seconds after its spill.
        public static double PileShare(double since)
        {
            if (since < PileDelay) return 0;
            double s = since - PileDelay;
            if (s < PileSeconds) return s / PileSeconds;
            s -= PileSeconds;
            if (s < PileHold) return 1;
            s -= PileHold;
            return s < PileReturn ? 1 - s / PileReturn : 0;
        }

        public static int DoorCode(int phase, double since) =>
            phase <= DoorRest ? 0 : ((phase & 3) << 6) | (int)Math.Min(DoorTenthsCap, Math.Max(0.0, Math.Floor(since * 10)));
        public static int DoorPhase(int code) => (code >> 6) & 3;
        public static double DoorSince(int code) => (code & DoorTenthsCap) / 10.0;

        // Where a gallery's rack is: on the even galleries it leaves the west end a pocket, on the odd ones the east end.
        public static double RackX(int gallery, double t)
        {
            double from = -(TerraceHalf - RackPocket), run = TerraceHalf - 1 - from, leg = run / RackSpeed, dwell = RackCycle / 2 - leg;
            double tau = Wrap(t + 2.3 * gallery, RackCycle);
            double u = tau < leg ? tau / leg : tau < leg + dwell ? 1 : tau < 2 * leg + dwell ? 1 - (tau - leg - dwell) / leg : 0;
            return (gallery % 2 == 0 ? 1 : -1) * (from + run * u);
        }

        // ------------------------------------------------------------------ ② the pearl necklace way

        // Two ways of pearls run north from the top gallery's edge (NeckZ0) to the clasp platform (NeckZ1), one either side of
        // the middle line, level with the gallery (WayY). A way is two strings side by side - the inner one InnerX from the
        // middle line, the outer one StrandGap farther out - so it is about three pearls wide and a pawn in front can be
        // passed. The pearls are fixed on their strings: PearlDiameter across with their tops cut flat PearlFlat across,
        // PearlPitch apart along a string, in runs (PearlRuns) with RunGap of nothing between one run's last flat and the
        // next run's first - the same on both strings and both ways, so the gaps are rows to jump. A pearl that someone lands
        // on shakes, and the shake runs along the strings (Pearls.cs).
        public const double WayY = TopY, NeckZ0 = TopZ1, NeckZ1 = 50.1, PearlLip = 0.05, InnerX = 9.6, StrandGap = 1.3, PearlDiameter = 1.6,
                            PearlFlat = 1.0, PearlPitch = 1.05, RunGap = 1.2;
        public static readonly int[] PearlRuns = { 5, 7, 4, 3, 5, 2 };
        public static readonly double[] PearlZs = PearlMiddles();
        public static int PearlsPerStrand => PearlZs.Length;

        static double[] PearlMiddles()
        {
            int n = 0;
            foreach (int r in PearlRuns) n += r;
            var z = new double[n];
            double edge = NeckZ0 + PearlLip;
            int i = 0;
            foreach (int r in PearlRuns)
            {
                for (int k = 0; k < r; k++) z[i++] = edge + PearlFlat / 2 + k * PearlPitch;
                edge += (r - 1) * PearlPitch + PearlFlat + RunGap;
            }
            return z;
        }

        // 0 the west way, 1 the east one; strand 0 the inner string, 1 the outer one.
        public static int WaySide(int way) => way == 0 ? SideWest : SideEast;
        public static double StrandX(int way, int strand) => WaySide(way) * (InnerX + strand * StrandGap);
        // The pearl ways' inner edge (the inner flats' edge, from the middle line) and their outer reach (the outer pearls'
        // sides), the way's middle; and how far over a pearl's middle its flat lies.
        public const double WayEdge = InnerX - PearlFlat / 2, WayOuter = InnerX + StrandGap + PearlDiameter / 2, WayMiddle = InnerX + StrandGap / 2;
        public static double PearlFlatRise => Math.Sqrt(PearlDiameter * PearlDiameter - PearlFlat * PearlFlat) / 2;
        // The run a pearl is in, and whether a gap lies right before it.
        public static int PearlRun(int pearl)
        {
            for (int r = 0; r < PearlRuns.Length; r++)
            {
                if (pearl < PearlRuns[r]) return r;
                pearl -= PearlRuns[r];
            }
            return -1;
        }

        public static bool PearlAfterGap(int pearl) => pearl > 0 && PearlZs[pearl] - PearlZs[pearl - 1] > PearlPitch + 1e-6;

        // The pearl a point is over, or -1: within the flat's reach of a pearl's middle along the way and across it.
        public static int PearlNear(double z, double reach)
        {
            for (int j = 0; j < PearlZs.Length; j++)
                if (Math.Abs(z - PearlZs[j]) <= reach) return j;
            return -1;
        }

        // ------------------------------------------------------------------ the tailor's shears

        // A pair of shears floats between the two pearl ways, along the way, its screw at (PivotX, PivotZ): nothing holds
        // it up (the user, 12-10: "그냥 가위가 공중에 떠있는 상태로 만들어줘"). Shut, it lies along the middle line farther from
        // either way than the longest leap: nobody gets on or off. It opens ShearOpen degrees an arm - just far enough that
        // its finger ring comes a jump from one way and its blade's point a jump from the other - and is held open while a
        // pawn runs an arm from ring to point, onto the other way: the way round whoever blocks a pearl way. Whoever is still
        // on it when it shuts rides it shut and gets off at the next opening.
        //   an arm   the blade on one side of the screw (north of it), a cross piece through the screw, and the shank and
        //            finger ring on the other side (south of it), as a real pair's. The numbers below are the arm whose blade
        //            lies east, shut, in the screw's own frame (x east, z north); the other arm is its mirror in x. The east
        //            blade's arm lies on top (ShearTop), the other ShearStack under it, so the two cross at the screw as a
        //            pair's blades do. Opening, the east blade turns east and its ring west: held open, that arm runs from a
        //            ring by the west way (south) to a point by the east way (north), and the other arm the other way round -
        //            both crossings go on along the way.
        //   blade    from ArmFrom to BladeLength north of the screw, its inner edge BladeSeam / 2 from the seam, its outer
        //            edge BladeRoot from the seam at ArmFrom and BladeTip at the point.
        //   cross    from the blade's root corners to the shank's: the piece the screw passes through.
        //   shank    from ArmFrom south of the screw, ShankWide wide there, widening to ShankFlare at ShankTo on its outer
        //            edge and running to ShankPoint on its inner one: it reaches into the ring and stops short of the hole.
        //   ring     an oval ring about (-RingAside, -RingAlong), RingHalfWide by RingHalfLong outside and HoleHalfWide by
        //            HoleHalfLong inside (the finger hole is a hole: no floor), built of RingSegments parts. The two rings
        //            lie HandleSlit apart when shut.
        public const double PivotX = 0, PivotZ = 33.5, ShearTop = WayY, ShearStack = 0.03,
                            ArmFrom = 3.2, BladeLength = 12.4, BladeRoot = 1.95, BladeTip = 1.3, BladeThick = 0.5, BladeSeam = 0.06;
        public const double HandleSlit = 0.1, ShankWide = 1.5, ShankFlare = 2.7, ShankTo = 6.3, ShankPoint = 7.6,
                            RingAside = 1.75, RingAlong = 8.15, RingHalfWide = 1.7, RingHalfLong = 2.7, HoleHalfWide = 0.6, HoleHalfLong = 1.3;
        public const int RingSegments = 16;
        public static readonly double[] BladeOutlineX = { BladeSeam / 2, BladeRoot, BladeTip, BladeSeam / 2 },
                                        BladeOutlineZ = { ArmFrom, ArmFrom, BladeLength, BladeLength },
                                        CrossOutlineX = { BladeSeam / 2, BladeRoot, -HandleSlit / 2, -HandleSlit / 2 - ShankWide },
                                        CrossOutlineZ = { ArmFrom, ArmFrom, -ArmFrom, -ArmFrom },
                                        ShankOutlineX = { -HandleSlit / 2, -HandleSlit / 2 - ShankWide, -HandleSlit / 2 - ShankFlare, -HandleSlit / 2 },
                                        ShankOutlineZ = { -ArmFrom, -ArmFrom, -ShankTo, -ShankPoint };
        // A cycle: shut, opening (eased), held open, closing (eased; the snip). Held long enough to sprint an arm from ring
        // to point with a jump at each end.
        public const double ShearOpen = 30, ShearShut = 3.0, ShearOpening = 2.5, ShearHeld = 7.0, ShearClosing = 2.5,
                            ShearCycle = ShearShut + ShearOpening + ShearHeld + ShearClosing, ShearCue = 1.0;

        // Degrees each arm stands open.
        public static double ShearAngle(double t)
        {
            double tau = Wrap(t, ShearCycle);
            if (tau < ShearShut) return 0;
            tau -= ShearShut;
            if (tau < ShearOpening) return ShearOpen * Smooth(tau / ShearOpening);
            tau -= ShearOpening;
            if (tau < ShearHeld) return ShearOpen;
            return ShearOpen * (1 - Smooth((tau - ShearHeld) / ShearClosing));
        }

        // Whether the shears are held open.
        public static bool ShearHeldAt(double t)
        {
            double tau = Wrap(t, ShearCycle);
            return tau >= ShearShut + ShearOpening && tau < ShearShut + ShearOpening + ShearHeld;
        }

        // The lamps by both ways' crossings: Go while the shears are held open, Warn in the last ShearCue of that, Stop while
        // they are shut or move.
        public static Cue ShearCueAt(double t)
        {
            double tau = Wrap(t, ShearCycle), held = ShearShut + ShearOpening;
            if (tau < held || tau >= held + ShearHeld) return Cue.Stop;
            return tau < held + ShearHeld - ShearCue ? Cue.Go : Cue.Warn;
        }

        // Where a point of an arm is when the shears stand `angle` degrees open: (x, z) as the arm whose blade lies east has
        // it when shut, in the screw's frame; `side` is the side that arm's blade lies on.
        public static double ArmX(int side, double x, double z, double angle)
        {
            double a = angle * Math.PI / 180.0;
            return PivotX + side * (x * Math.Cos(a) + z * Math.Sin(a));
        }

        public static double ArmZ(double x, double z, double angle)
        {
            double a = angle * Math.PI / 180.0;
            return PivotZ - x * Math.Sin(a) + z * Math.Cos(a);
        }

        // A point of a ring's outer line (outer) or of its hole, `degrees` round it, as the arm above has it when shut.
        public static double RingX(double degrees, bool outer) =>
            -RingAside + (outer ? RingHalfWide : HoleHalfWide) * Math.Cos(degrees * Math.PI / 180.0);
        public static double RingZ(double degrees, bool outer) =>
            -RingAlong + (outer ? RingHalfLong : HoleHalfLong) * Math.Sin(degrees * Math.PI / 180.0);

        // How far from the middle line an arm reaches at `angle`: on its ring's side (the outer line of the ring) and on its
        // blade's side (the blade's outline), and the pit that leaves to the pearl ways' inner edge. Shut, more than the
        // longest leap; held open, a jump.
        public static double RingReach(double angle)
        {
            double a = angle * Math.PI / 180.0, wide = RingHalfWide * Math.Cos(a), along = RingHalfLong * Math.Sin(a);
            return RingAside * Math.Cos(a) + RingAlong * Math.Sin(a) + Math.Sqrt(wide * wide + along * along);
        }

        public static double TipReach(double angle)
        {
            double best = double.MinValue;
            for (int i = 0; i < BladeOutlineX.Length; i++) best = Math.Max(best, ArmX(SideEast, BladeOutlineX[i], BladeOutlineZ[i], angle) - PivotX);
            return best;
        }

        public static double RingGap(double angle) => WayEdge - RingReach(angle);
        public static double TipGap(double angle) => WayEdge - TipReach(angle);
        public static double ShearGap(double angle) => Math.Min(RingGap(angle), TipGap(angle));

        // Where round its ring's outer line (degrees, as RingX has them) an arm's ring reaches farthest from the middle line
        // when the shears stand `angle` open.
        public static double RingFarDegrees(double angle)
        {
            double a = angle * Math.PI / 180.0;
            return 180 + Math.Atan2(RingHalfLong * Math.Sin(a), RingHalfWide * Math.Cos(a)) * 180.0 / Math.PI;
        }

        // Where along the way the ring's farthest point and the blade's point stand when the shears are held open: the two
        // crossings on each way, a ring (of the arm whose blade lies across) and a point.
        public static double RingCrossZ => ArmZ(RingX(RingFarDegrees(ShearOpen), true), RingZ(RingFarDegrees(ShearOpen), true), ShearOpen);
        public static double TipCrossZ => ArmZ(BladeTip, BladeLength, ShearOpen);

        // ------------------------------------------------------------------ the pendulums

        // PendulumCount over each pearl way, a pair to a beam hung from the roof, the two of a pair mirrors. A bob
        // PendulumDisc across and PendulumThick thick hangs PendulumChain under a pivot PendulumAside from the middle line (a
        // little outward of the way's middle); it swings PendulumSwing either side, inward over the way and out past its
        // outer edge, never as far in as the open shears. At the bottom of its swing its rim passes PendulumClear over the
        // pearls. A hit throws along the bob's way at PendulumHit and up at PendulumLift.
        public const int PendulumCount = 3;
        public const double PendulumChain = 14, PendulumSwing = 2.4, PendulumDisc = 2.6, PendulumThick = 0.6, PendulumClear = 0.3,
                            PendulumAside = 10.75, PendulumHit = 4.5, PendulumLift = 1.5;
        // Where along the way each pair hangs (clear of the shears' crossings), seconds a swing there and back, and where in
        // it a pendulum is at clock 0 (turns).
        public static readonly double[] PendulumZ = { 20.2, 33.0, 39.4 }, PendulumPeriod = { 4.2, 4.8, 4.5 }, PendulumPhase = { 0, 0.35, 0.7 };

        public static double PendulumAmplitude => Math.Asin(PendulumSwing / PendulumChain) * 180.0 / Math.PI;
        // Degrees from straight down; positive is inward (toward the middle line), on both ways.
        public static double PendulumAngle(int i, double t) =>
            PendulumAmplitude * Math.Sin(2 * Math.PI * (t / PendulumPeriod[i] % 1.0 + PendulumPhase[i]));
        public static double PendulumPivotX(int way, int i) => WaySide(way) * PendulumAside;
        public static double PendulumPivotY(int i) => WayY + PendulumClear + PendulumDisc / 2 + PendulumChain;
        public static double PendulumPivotZ(int i) => PendulumZ[i];
        // The bob's middle at `t`.
        public static double PendulumBobX(int way, int i, double t) =>
            WaySide(way) * (PendulumAside - PendulumChain * Math.Sin(PendulumAngle(i, t) * Math.PI / 180.0));
        public static double PendulumBobY(int i, double t) => PendulumPivotY(i) - PendulumChain * Math.Cos(PendulumAngle(i, t) * Math.PI / 180.0);

        // ------------------------------------------------------------------ the clasp platform and the slide

        // Both pearl ways end on the clasp platform; the slide leaves from the middle of its north edge (as far from either
        // way's end) and turns west and down to the merge: an arc about (SlideCX, SlideCZ), SlideRadius to its middle line,
        // SlideWide wide, from plan angle 0 (the platform's edge, heading north) to 90 degrees (heading west onto the merge
        // floor), dropping SlideDrop evenly, banked SlideBank degrees inward with a lip SlideLip high on its outer edge.
        // Steeper than a pawn walks: it slides, and it is the fastest way down. Three button bumpers stand on it. The bank
        // eases in over the first SlideBankIn degrees of the turn and out over the last SlideBankOut; the slide is built of
        // SlideSegments parts. Its foot lies north of the dress's way off, so nobody slides onto whoever comes off the dress.
        public const double ClaspZ0 = NeckZ1, ClaspZ1 = 54.1, ClaspHalf = 12.5, ClaspY = WayY;
        public const double SlideCX = -10, SlideCZ = ClaspZ1, SlideRadius = 10, SlideWide = 5, SlideDrop = WayY - Ground, SlideBank = 8, SlideLip = 0.6;
        public const double SlideBankIn = 15, SlideBankOut = 22.5;
        public const int SlideSegments = 24;
        public static readonly double[] ButtonRadius = { 8.9, 11.0, 8.9 }, ButtonAngle = { 26, 50, 73 };
        public const double ButtonDiameter = 1.5, ButtonTall = 0.9;
        // The slide's foot: where its middle line meets the merge floor.
        public const double SlideFootX = SlideCX, SlideFootZ = SlideCZ + SlideRadius;

        public static double SlideLength => Math.PI / 2 * SlideRadius;
        public static double SlideSlope => Math.Atan2(SlideDrop, SlideLength) * 180.0 / Math.PI;
        // A point of the slide's middle line at plan angle `degrees` (0..90).
        public static double SlideX(double degrees, double radius) => SlideCX + radius * Math.Cos(degrees * Math.PI / 180.0);
        public static double SlideZ(double degrees, double radius) => SlideCZ + radius * Math.Sin(degrees * Math.PI / 180.0);
        public static double SlideY(double degrees) => ClaspY - SlideDrop * degrees / 90.0;

        // The bank at plan angle `degrees`: none where the slide leaves the platform, eased in over SlideBankIn degrees, all
        // of SlideBank through the turn and eased out over the last SlideBankOut, so both ends meet level floors edge to edge.
        public static double SlideBankAt(double degrees) =>
            SlideBank * Math.Max(0.0, Math.Min(1.0, Math.Min(degrees / SlideBankIn, (90.0 - degrees) / SlideBankOut)));

        // The height of the slide at plan angle `degrees`, `radius` from its centre: the middle line's height, and the bank
        // lifts whatever lies outside it and lowers what lies inside.
        public static double SlideTop(double degrees, double radius) =>
            SlideY(degrees) + (radius - SlideRadius) * Math.Tan(SlideBankAt(degrees) * Math.PI / 180.0);

        // ------------------------------------------------------------------ ③ the ironing floor: the dress and the irons

        // A giant dress spread on the floor under the pearl ways, from the terraces' north face to the merge; its north end is
        // walled (DressWallTall) but for the west part (DressExitX0..DressExitX1), the one way off it onto the merge floor -
        // the slide comes down onto that floor north of it, from the side, so the sliders never land on whoever comes off the
        // dress.
        public const double DressX0 = -HallHalf, DressX1 = HallHalf, DressZ0 = NeckZ0, DressZ1 = NorthZ0, DressExitX0 = -HallHalf, DressExitX1 = -7,
                            DressWallTall = 3;
        // Its wrinkles: RidgeRows ridges across it, RidgePitch apart from RidgeZ0, each cut in RidgeCols cells RidgeCell long
        // (RidgeTall high - a hop - and RidgeThick through). An iron passing over a cell presses it flat (RidgeDown), it stays
        // flat RidgeHold after the iron has left it, and it crumples up again in RidgeUp: behind an iron lies a flat lane for
        // a while, the fast way and the risky one. A cell flat sinks RidgeSink, just under the dress. Which cells an iron
        // covers when is worked out once from the irons' paths (RidgeLead round each iron's sole, sampled every RidgeSample
        // of IronPeriod, the one period every iron's path repeats in).
        public const int RidgeRows = 12, RidgeCols = 15;
        public const double RidgeZ0 = 19.5, RidgePitch = 3, RidgeCell = 2, RidgeTall = 0.45, RidgeThick = 0.8, RidgeSink = RidgeTall + 0.02;
        public const double RidgeDown = 0.2, RidgeHold = 5, RidgeUp = 2, RidgeLead = 1.0, RidgeSample = 0.05;

        public static double RidgeX(int col) => DressX0 + RidgeCell * (col + 0.5);
        public static double RidgeZ(int row) => RidgeZ0 + RidgePitch * row;

        // Four irons, a sole IronWide by IronLong (long along the way it faces), IronTall high, each pushed on its own path,
        // all repeating in IronPeriod:
        //   0  the shuttle    east and west across the south of the dress at IronShuttleZ, between -IronShuttleX and
        //                     IronShuttleX: IronSlide[0] a leg (eased), IronDwell[0] at either end; it faces east always.
        //   1  the figure 8   about (0, IronEightZ): x IronEightX either side, z IronEightDeep, once round in IronPeriod.
        //   2  the big oval   about (IronOvalX, IronOvalZ), IronOvalWide by IronOvalDeep, slowly, once round in IronPeriod.
        //   3  the guard      north and south at IronGuardX in front of the dress's way off, between IronGuardZ0 and
        //                     IronGuardZ1: IronSlide[3] a leg, IronDwell[3] at either end; it faces north always.
        // The figure 8 and the oval face the way they go. A hit throws along the iron's way at IronHitAlong and up at
        // IronHitUp, and knocks down. The two shuttles puff a ring of steam SteamDelay after they stop, for SteamLong: bodies
        // within SteamRadius of the iron's middle are pushed away at SteamPush. Their lids whistle IronCue before they leave.
        public const double IronWide = 2.6, IronLong = 4.0, IronTall = 2.2, IronPeriod = 24;
        public const int IronCount = 4;
        public const double IronShuttleZ = 23, IronShuttleX = 10.5, IronEightZ = 32, IronEightX = 7.5, IronEightDeep = 3, IronOvalX = 2, IronOvalZ = 43.5,
                            IronOvalWide = 9, IronOvalDeep = 3.5, IronGuardX = -11, IronGuardZ0 = 47.5, IronGuardZ1 = 53.5;
        public static readonly double[] IronSlide = { 10.0, 0, 0, 2.5 }, IronDwell = { 2.0, 0, 0, 1.5 }, IronLag = { 0, 0, 0, 0.7 };
        public const double IronHitAlong = 3.5, IronHitUp = 1.5, SteamRadius = 2.6, SteamPush = 3.0, SteamDelay = 0.35, SteamLong = 0.3,
                            IronCue = 0.5;

        static bool Shuttles(int i) => i == 0 || i == 3;
        public static double IronCycle(int i) => Shuttles(i) ? 2 * (IronSlide[i] + IronDwell[i]) : IronPeriod;

        // A shuttle's place in its cycle: the time since it last left an end, and whether it is going back.
        static double IronTau(int i, double t, out bool back)
        {
            double half = IronSlide[i] + IronDwell[i], tau = Wrap(t - IronLag[i], 2 * half);
            back = tau >= half;
            return back ? tau - half : tau;
        }

        // How far along its leg a shuttle is (0 one end, 1 the other).
        static double ShuttleShare(int i, double t)
        {
            double tau = IronTau(i, t, out bool back), u = Smooth(Math.Min(1, tau / IronSlide[i]));
            return back ? 1 - u : u;
        }

        static double Turns(double t) => 2 * Math.PI * Wrap(t, IronPeriod) / IronPeriod;

        public static double IronXAt(int i, double t)
        {
            switch (i)
            {
                case 0: return -IronShuttleX + 2 * IronShuttleX * ShuttleShare(0, t);
                case 1: return IronEightX * Math.Sin(Turns(t));
                case 2: return IronOvalX + IronOvalWide * Math.Cos(Turns(t));
                default: return IronGuardX;
            }
        }

        public static double IronZAt(int i, double t)
        {
            switch (i)
            {
                case 0: return IronShuttleZ;
                case 1: return IronEightZ + IronEightDeep * Math.Sin(2 * Turns(t));
                case 2: return IronOvalZ - IronOvalDeep * Math.Sin(Turns(t));
                default: return IronGuardZ0 + (IronGuardZ1 - IronGuardZ0) * ShuttleShare(3, t);
            }
        }

        // The way an iron faces (degrees from +z toward +x): the shuttles always the same way, the others along their paths.
        public static double IronYaw(int i, double t)
        {
            double w = 2 * Math.PI / IronPeriod, a = Turns(t);
            switch (i)
            {
                case 0: return 90;
                case 1: return Math.Atan2(IronEightX * w * Math.Cos(a), 2 * IronEightDeep * w * Math.Cos(2 * a)) * 180.0 / Math.PI;
                case 2: return Math.Atan2(-IronOvalWide * w * Math.Sin(a), -IronOvalDeep * w * Math.Cos(a)) * 180.0 / Math.PI;
                default: return 0;
            }
        }

        public static bool IronMoving(int i, double t) => !Shuttles(i) || IronTau(i, t, out _) < IronSlide[i];

        // Whether a shuttle is going its way out (east, north) when it moves.
        public static bool IronOut(int i, double t)
        {
            IronTau(i, t, out bool back);
            return !back;
        }

        public static bool IronSteaming(int i, double t)
        {
            if (!Shuttles(i)) return false;
            double since = IronTau(i, t, out _) - IronSlide[i];
            return since >= SteamDelay && since < SteamDelay + SteamLong;
        }

        // The lamp on an iron's lid: red while it moves, blinking IronCue before a shuttle leaves an end.
        public static Cue IronCueAt(int i, double t)
        {
            if (!Shuttles(i)) return Cue.Stop;
            double tau = IronTau(i, t, out _), stop = IronSlide[i] + IronDwell[i];
            if (tau < IronSlide[i]) return Cue.Stop;
            return tau >= stop - IronCue ? Cue.Warn : Cue.Off;
        }

        // Whether iron i's sole, grown by `grow` all round, overlaps the box x0..x1 by z0..z1 at `t` (separating axes).
        public static bool IronOver(int i, double t, double grow, double x0, double x1, double z0, double z1)
        {
            double cx = IronXAt(i, t), cz = IronZAt(i, t), yaw = IronYaw(i, t) * Math.PI / 180.0;
            double hw = IronWide / 2 + grow, hl = IronLong / 2 + grow;
            // The sole's own axes: across (x) and along (z) in its frame, in the section frame.
            double ax = Math.Cos(yaw), az = -Math.Sin(yaw), lx = Math.Sin(yaw), lz = Math.Cos(yaw);
            double bx = (x0 + x1) / 2, bz = (z0 + z1) / 2, bw = (x1 - x0) / 2, bd = (z1 - z0) / 2;
            double dx = bx - cx, dz = bz - cz;
            // The box's axes.
            if (Math.Abs(dx) > bw + Math.Abs(ax) * hw + Math.Abs(lx) * hl) return false;
            if (Math.Abs(dz) > bd + Math.Abs(az) * hw + Math.Abs(lz) * hl) return false;
            // The sole's axes.
            if (Math.Abs(dx * ax + dz * az) > hw + bw * Math.Abs(ax) + bd * Math.Abs(az)) return false;
            if (Math.Abs(dx * lx + dz * lz) > hl + bw * Math.Abs(lx) + bd * Math.Abs(lz)) return false;
            return true;
        }

        // Every cell's spans of being covered by an iron within one IronPeriod (seconds from a whole number of periods; a
        // span that runs over a period's end starts before 0), worked out once.
        static double[][] ridgeFrom, ridgeTo;

        static void RidgeSpans()
        {
            if (ridgeFrom != null) return;
            int steps = (int)Math.Round(IronPeriod / RidgeSample), cells = RidgeRows * RidgeCols;
            var from = new double[cells][];
            var to = new double[cells][];
            var covered = new bool[steps];
            var a = new System.Collections.Generic.List<double>();
            var b = new System.Collections.Generic.List<double>();
            for (int cell = 0; cell < cells; cell++)
            {
                int row = cell / RidgeCols, col = cell % RidgeCols;
                double x0 = RidgeX(col) - RidgeCell / 2, x1 = x0 + RidgeCell, z0 = RidgeZ(row) - RidgeThick / 2, z1 = z0 + RidgeThick;
                bool any = false;
                for (int s = 0; s < steps; s++)
                {
                    double t = s * RidgeSample;
                    bool on = false;
                    for (int i = 0; i < IronCount && !on; i++) on = IronOver(i, t, RidgeLead, x0, x1, z0, z1);
                    covered[s] = on;
                    any |= on;
                }
                a.Clear();
                b.Clear();
                if (any)
                {
                    bool all = true;
                    foreach (bool c in covered) all &= c;
                    if (all)
                    {
                        a.Add(-IronPeriod);
                        b.Add(2 * IronPeriod);
                    }
                    else
                    {
                        // Start the walk at a step that is not covered, so no span is cut in two.
                        int first = 0;
                        while (covered[first]) first++;
                        for (int k = 1; k <= steps; k++)
                        {
                            int s = (first + k) % steps, prev = (first + k - 1) % steps;
                            if (covered[s] && !covered[prev])
                            {
                                int end = s;
                                while (covered[(end + 1) % steps]) end = (end + 1) % steps;
                                double start = s * RidgeSample, stop = (end + 1) * RidgeSample;
                                if (stop <= start) stop += IronPeriod;
                                a.Add(start);
                                b.Add(stop);
                            }
                        }
                    }
                }
                from[cell] = a.ToArray();
                to[cell] = b.ToArray();
            }
            ridgeTo = to;
            ridgeFrom = from;
        }

        // How many times within one IronPeriod an iron passes over a cell (validators and tests).
        public static int RidgePasses(int row, int col)
        {
            RidgeSpans();
            return ridgeFrom[row * RidgeCols + col].Length;
        }

        // How flat a cell is (0 crumpled .. 1 pressed flat) at `t`: of every pass of an iron, the most - pressing down from the
        // pass's start, flat until RidgeHold after its end, crumpling up over RidgeUp.
        public static double RidgeFlat(int row, int col, double t)
        {
            RidgeSpans();
            int cell = row * RidgeCols + col;
            double[] from = ridgeFrom[cell], to = ridgeTo[cell];
            if (from.Length == 0) return 0;
            double tau = Wrap(t, IronPeriod), best = 0;
            for (int k = 0; k < from.Length && best < 1; k++)
                for (int n = -1; n <= 1; n++)
                {
                    double start = from[k] + n * IronPeriod, end = to[k] + n * IronPeriod, f;
                    if (tau < start) continue;
                    if (tau < start + RidgeDown) f = (tau - start) / RidgeDown;
                    else if (tau <= end + RidgeHold) f = 1;
                    else if (tau < end + RidgeHold + RidgeUp) f = 1 - (tau - end - RidgeHold) / RidgeUp;
                    else f = 0;
                    if (f > best) best = f;
                }
            return Math.Min(1.0, best);
        }

        // The top of a cell at `t`.
        public static double RidgeTop(int row, int col, double t) => Ground + RidgeTall - RidgeSink * RidgeFlat(row, col, t);

        // ------------------------------------------------------------------ the merge and ④ the robe rails

        // The slide's foot and the dress's way off both come out on the merge floor, which runs on under the two round rails
        // RailRadius about (Rail1X, RailZ) and (Rail2X, RailZ) - no pit: whoever falls off a robe lands on the floor and tries
        // again. RobeCount robes a rail, RobeWide by RobeTall, one turn in RailTurn. Rail 1's robes go east -> north -> west
        // (plan angle rising from 0), rail 2's east -> south -> west (falling from 0): where the rails meet both go south,
        // side by side. A robe's hem: HemLow over the merge floor, HemMid at the hand-over, HemHigh over the west landing,
        // which stands WestY (half a metre under HemHigh) high: the robes are the only way up. Rail 1's east point lies
        // SlideRunOut west of the slide's foot.
        public const double SlideRunOut = 7.5, RailRadius = 6, Rail1X = SlideFootX - SlideRunOut - RailRadius, Rail2X = Rail1X - 13, RailZ = SlideFootZ,
                            RailTurn = 13.0, RobeWide = 1.6, RobeTall = 3.2, RobeThick = 0.3;
        public const int RobeCount = 8;
        public const double HemLow = Ground + 0.5, HemMid = 3.7, HemHigh = 6.9;
        // The merge floor the checkpoint after the slide and the dress covers: from rail 1's east point to past the slide's
        // foot, across the whole north part.
        public const double MergeX0 = Rail1X + RailRadius + 0.5, MergeX1 = -4, MergeZ0 = NorthZ0, MergeZ1 = HallZ1;
        // The low brush (rail 1's north point) sweeps the lowest Brush1Band of a robe. The travelling brush (rail 2's south
        // point) is a head Brush2Band tall that dwells Brush2Dwell at the hem and Brush2Travel up and moves between in the rest of
        // Brush2Cycle. A covered way on each rail's home half scrapes riders off.
        public const double Brush1Band = 1.7, Brush2Band = 2.75, Brush2Travel = 1.7, Brush2Cycle = 6.0, Brush2Dwell = 2.0, BrushWide = 2.6;
        // A robe is climbed on its outer face only (its inner face is lined), and its top carries on ShelfIn toward the
        // rail's middle as the hanger's shelf: whoever climbs over the top stands there and rides. So the travelling brush is
        // a tall head: down, it leaves only the shelf free; Brush2Travel up, it leaves the lowest Brush2Travel of the robe
        // free and sweeps the shelf.
        public const double ShelfIn = 0.7, ShelfThick = 0.1, ShelfSweep = PawnTall + 0.3;
        public const double Scraper1Angle = 265, Scraper2Angle = 90;
        // Where the brushes stand (plan angles of their rails) and the box they are judged in: BrushWide along the rail,
        // BrushReach either side of its line (a pawn on either face of a robe), as tall as the band. A cover takes the whole
        // robe, ScraperLong along the rail. Whoever has a part in the box lets go and is nudged BrushPush outward.
        public const double Brush1Angle = 90, Brush2Angle = -90, BrushReach = 1.1, BrushPush = 1.5, ScraperLong = 1.6;
        // The rail's bar runs RailRise over the robes' tops: over the head of a pawn that stands on a shelf.
        public const double RailRise = 1.55;
        // The hat-box island under the hand-over (a jump under the hems there), and the west landing (its tongue runs under
        // rail 2's west point) that reaches north to the gate.
        public const double MidX0 = Rail1X - RailRadius - 3.5, MidX1 = Rail1X - RailRadius + 2.5, MidZ0 = RailZ - 4.5, MidZ1 = RailZ + 1.5,
                            MidY = HemMid - IslandUnderHem;
        public const double WestX0 = HallWestX, WestX1 = Rail2X - RailRadius - 1, WestZ0 = RailZ - 4.5, WestZ1 = HallZ1, WestTongueX1 = WestX1 + 3,
                            WestTongueZ0 = RailZ - 1.2, WestTongueZ1 = RailZ + 5, WestY = HemHigh - 0.5;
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

        // ------------------------------------------------------------------ the gate

        // At the west landing's north end, the gate in the hall's north wall: GateWide wide and GateTall high, a lamp over it.
        // The exit stands in the gate, on the wall's outer face.
        public const double GateX = (WestX0 + WestX1) / 2, GateZ = HallZ1, GateWide = 6, GateTall = 8;
        public const double ExitX = GateX, ExitY = WestY, ExitZ = GateZ;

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

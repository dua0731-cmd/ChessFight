using System;

namespace ChessFight.Network
{
    // The Royal Wardrobe (왕실 옷방): the grey box of level design draft v0.2 (R966,
    // Docs/PawnRush/PAWN_RUSH_ROYAL_WARDROBE_DESIGN_v0.2.md) for the late obstacle slot (slot 5's drafts, after the vault),
    // built R967-R969, laid out anew in R1027, R1028 and R1055, and from R1057 (the user's plan of 12-11, design §28) one
    // straight hall north:
    //   the doorway -> ① into the wardrobe (three storeys of wardrobes) -> the fork on the top gallery -> ② two lanes of three
    //   open jewelry chests, the players' choice: the west one, "the beat lane" (rings, the scepter, the crown), the east one,
    //   "the jostling lane" (tiaras, earrings, the big trunk) -> the landing -> ③ the tailor's shears, two pairs end to end
    //   (R1060, the user's plan of 12-13) -> the cutting table -> ④ the robe rails three times over, each a storey up, a
    //   rest platform after each -> the gate.
    //   Whoever falls off a chest comes back to the fork, the tray or the cushion (R1202), whichever they reached last; off the shears, to the landing; off a robe, to the floor before it.
    // Gone since R1057: the pearl necklace way, the tailor's shears, the pendulums, the clasp platform and its slide, the
    // ironing floor and the merge floor (their rules, builders and checks are in the commits up to R1055, 4f5e802a).
    // The layout the builder places by, the timing of every machine and the queries the cues, validators and bots ask,
    // worked out from numbers alone so every PC moves the wardrobe alike from the shared obstacle clock and the Core tests
    // check it without Unity. This file is the truth.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. The entry is (EntryX, 0, 0) in the middle
    //           of the 12 m threshold; the exit (ExitX, ExitY, ExitZ) in the gate, exit yaw 0. The hall is x -HallHalf ..
    //           HallHalf, z 0 .. HallZ1.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (the true
    //           wardrobes, the rings' speeds, where the big trunk puts people, the empty hangers) comes from an integer hash
    //           of the seed and the part's own number. One thing is not a function of the clock (StateDrivenMover): the
    //           wardrobes' doors (the authority judges who climbs which).
    //   sides   -1 west, +1 east (SideWest, SideEast), as the vault's; lanes 0 west, 1 east.
    // The chests are RoyalWardrobeRules.Chests.cs, the shears .Shears.cs, the robe rails .Robes.cs; the way, the checkpoints
    // and the beats .Route.cs.
    public static partial class RoyalWardrobeRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        public const int SideWest = -1, SideEast = 1;

        // ------------------------------------------------------------------ frame, the hall, the pawn

        public const double Ground = 0, EntryX = 0, StartX = EntryX, StartZ = 3;
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, ClimbSpeed = 1.2, BodyHalf = 0.3;
        // The pawn (RagdollPawn, read from the code on 2026-12-01): its hips stand PawnHips over its soles, the top of its head
        // PawnTall; a jump lifts it JumpRise - up at JumpUp, RiseGravity taking that off and FallGravity bringing it down.
        // StepLip: the highest lip it walks onto by itself.
        public const double PawnHips = 0.256, PawnTall = 1.02, PawnChest = PawnHips + 0.2, JumpRise = 0.87, JumpUp = 4.9, RiseGravity = 13.73,
                            FallGravity = 15.79, StepLip = 0.25;
        // The longest leap a pawn makes on the level: a sprint jump and a dive as early as a dive counts as one (DiveEarliest
        // after take-off: RagdollPawn's coyote time still counts the first 0.12 s as the floor), measured at its chest. And
        // the plain sprint jump, at the hips.
        public const double DiveEarliest = 0.12;
        public static double LongestLeap => RoyalVaultRules.JumpDiveReach(0, SprintSpeed, DiveEarliest) + RoyalVaultRules.DiveChest;
        public static double SprintLeap => RoyalVaultRules.JumpReach(0, SprintSpeed);
        // FallDistanceRespawn's maxDrop: a pawn whose hips fall this far under the last floor it stood on is sent back to its
        // checkpoint. The volumes over the hall's floor (CatchY0..CatchY1) and higher up in the rails' pits send it back sooner.
        public const double FallRespawn = 8, CatchY0 = -2, CatchY1 = 2;
        // The hall: HallHalf either side of the middle line, from the entry's threshold to HallZ1 (Robes.cs), the north wall
        // with the gate. The south wall stands beside the 12 m entry under its lintel.
        public const double HallHalf = 15, WallThick = 0.6, ShellTop = 30, EntryHalf = 6, EntryLintelY = 7.5;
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
        // The top gallery (GalleryY(Storeys)) is the fork: the view over both lanes and the robe rails behind them.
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
        // A wardrobe's state, as the host sends it in one byte: its phase in the two high bits and the time since that phase began
        // in the six low ones. R1194: fine while something swings - DoorFine steps of DoorFineTick, longer than LidSeconds and than
        // PileDelay - and coarse after (DoorCoarseTick; DoorTimeCap: and longer). In tenths, as it was, every other PC's roof door and
        // hat boxes stayed up to a tenth behind for the whole swing: 23 degrees and 12 cm. A false wardrobe is only ever at rest or
        // spilled (DoorOpen).
        public const int DoorRest = 0, DoorOpen = 1, DoorClosing = 2, DoorTimeCap = 63, DoorFine = 32;
        public const double DoorFineTick = 0.01, DoorCoarseTick = 0.15;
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
        // The top gallery: the fork.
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

        public static int DoorCode(int phase, double since) => phase <= DoorRest ? 0 : ((phase & 3) << 6) | DoorTime(since);
        static int DoorTime(double since)
        {
            if (since < DoorFine * DoorFineTick) return Math.Min(DoorFine - 1, (int)Math.Max(0.0, Math.Floor(since / DoorFineTick + 1e-6)));
            return (int)Math.Min(DoorTimeCap, DoorFine + Math.Floor((since - DoorFine * DoorFineTick) / DoorCoarseTick + 1e-6));
        }
        public static int DoorPhase(int code) => (code >> 6) & 3;
        // Whether its time is one of the fine ones; and that time: the least it can be, fine or coarse (WardrobeDoors.ReadNet).
        public static bool DoorIsFine(int code) => (code & DoorTimeCap) < DoorFine;
        public static double DoorSince(int code)
        {
            int k = code & DoorTimeCap;
            return k < DoorFine ? k * DoorFineTick : DoorFine * DoorFineTick + (k - DoorFine) * DoorCoarseTick;
        }

        // Where a gallery's rack is: on the even galleries it leaves the west end a pocket, on the odd ones the east end.
        public static double RackX(int gallery, double t)
        {
            double from = -(TerraceHalf - RackPocket), run = TerraceHalf - 1 - from, leg = run / RackSpeed, dwell = RackCycle / 2 - leg;
            double tau = Wrap(t + 2.3 * gallery, RackCycle);
            double u = tau < leg ? tau / leg : tau < leg + dwell ? 1 : tau < 2 * leg + dwell ? 1 - (tau - leg - dwell) / leg : 0;
            return (gallery % 2 == 0 ? 1 : -1) * (from + run * u);
        }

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

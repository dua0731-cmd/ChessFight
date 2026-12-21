using System;

namespace ChessFight.Network
{
    // The Royal Chapel (왕실 예배당, R1131): the grey box of the user's level design specification v1.0 (12-22, "왕실 예배당
    // (Royal Chapel) 최종 레벨 디자인 명세서 v1.0"), built for the late obstacle slot (slot 5's drafts, after the King's cabinet)
    // as Late_3-6_RoyalChapel. The user's words with it: the numbers in each section are for us to judge and fit to an upper
    // palace map; the concept art only shows the mood. So the six beats and their devices are the specification's, and the
    // sizes and times below are ours (Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md says where and why they differ).
    // One way, no forks, south to north through a chapel laid out as a church is:
    //   the west loft (the entry balcony) -> ① the confessional screen: three revolving confessional drums -> ② the wax chute
    //   down into the nave (8 m), wax dripping from candle beams, two hot wicks that bounce -> ③ the organ screen: three bellows
    //   pedals whose updraft carries the pawns up to the organ loft (9 m) -> ④ the choir's great lectern: a giant book whose two
    //   leaves flip whoever stands on them over the spine's gutter -> (v2, 12-22: the user let us lengthen the way and lay it
    //   out anew) ⑤ the screen the organ stands on, climbed in two stages while its pipes speak one after another and blow
    //   climbers off -> the rood loft, then the fold: back south along the east tribune over the hall -> ⑥ bridge 1 across
    //   the hall, shut by a glass screen its bell's wave shatters -> the west tribune -> ⑦ bridge 2, the catch-up: three
    //   ropes, one the true bell's (the round's seed), two cracked bells that throw their ringer back -> ⑧ the altar steps
    //   under the rose window, and the crown arch.
    //   Whoever falls (off the loft, into the gutter, off a tribune or a bridge) drops more than FallRespawn and goes back to
    //   the last checkpoint.
    // Layout, timing and every query the machines, cues, validators and bots ask, worked out from numbers alone, so every PC
    // moves the chapel alike from the shared obstacle clock and the Core tests check it without Unity. This file is the truth.
    //   frame   the section frame: x across (east +), y up, +z the way on, metres. The entry is (0, 0, 0) in the middle of
    //           the 12 m threshold; the exit (0, ExitY, ExitZ) in the north wall's gate, exit yaw 0.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (when each
    //           candle beam drips and over which candle, which wick burns first) comes from an integer hash of the seed and
    //           the part's own number. What people set off (the drums, the pedals, the leaves, the bells) is state the
    //           authority judges and sends (ISectionNetPart): 2 bytes each, 24 in all. The organ's tune is on the clock.
    // The devices are RoyalChapelRules.Devices.cs; the way, the checkpoints and the beats .Route.cs.
    public static partial class RoyalChapelRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        // ------------------------------------------------------------------ frame and the pawn

        public const double Ground = 0, EntryX = 0, StartX = EntryX, StartZ = 3;
        // The pawn (numbers.md and RoyalWardrobeRules, read from the code): run, sprint, its height and hips, its jump, the
        // highest lip it walks onto, how steep a floor it walks up.
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, PawnTall = 1.02, PawnHips = 0.256, BodyHalf = 0.3, JumpRise = 0.87,
                            StepLip = 0.25, WalkSlopeMax = 19.5;
        // On a wall (numbers.md): up and sideways a second; a rook's one climb (a pawn's is longer), what a climb's stage
        // should stay under (80 % of it); how far from the face a climber's hips hang.
        public const double ClimbUp = 1.2, ClimbSide = .9, RookClimb = 6.7, ClimbStageMax = .8 * RookClimb, ClingOut = .45;
        // FallDistanceRespawn: hips this far under the last floor stood on send a pawn back to its checkpoint. A landing
        // faster than KnockSpeed knocks it down (the ragdoll's knockdown by fall height); a launch flies on Gravity.
        public const double FallRespawn = 8, KnockSpeed = 9, Gravity = 9.81;

        // ------------------------------------------------------------------ the hall

        // HallHalf either side of the middle line, from the entry's threshold (the south wall stands beside the 12 m entry,
        // under its lintel) to the north wall at ExitZ with the gate. The nave's floor is NaveY; north of the organ the
        // choir's floor lies far under the lectern and the bridges (DeepY), and nobody walks there.
        public const double HallHalf = 17, WallThick = 0.6, ShellTop = 30, EntryHalf = 6, EntryLintelY = 7.5, SlabDeep = 1, RailTall = 1.2, RailThick = .3;
        public const double NaveY = -8;

        // ------------------------------------------------------------------ maths

        public const double Rad = 180 / Math.PI;

        public static double Wrap(double t, double p)
        {
            double r = t % p;
            return r < 0 ? r + p : r;
        }

        public static double Clamp01(double u) => u < 0 ? 0 : u > 1 ? 1 : u;

        public static double Smooth(double u)
        {
            u = Clamp01(u);
            return u * u * (3 - 2 * u);
        }

        // Smooth's slope at u (per unit of u).
        public static double SmoothRate(double u) => u <= 0 || u >= 1 ? 0 : 6 * u * (1 - u);

        public static double Sin(double degrees) => Math.Sin(degrees / Rad);
        public static double Cos(double degrees) => Math.Cos(degrees / Rad);

        // A time since a phase began, in steps of `step` seconds as one byte (0 .. 255 steps).
        public static int SinceByte(double since, double step) => (int)Math.Max(0, Math.Min(255, Math.Floor(since / step + 1e-9)));
        public static double ByteSince(int code, double step) => (code & 255) * step;

        // The round's seed, a part's own number and a cycle's number into one well-mixed number.
        static uint Mix(int seed, int salt, long n) =>
            SeededSchedule.Hash(SeededSchedule.Hash(seed, salt), unchecked((uint)n) ^ unchecked((uint)(n >> 32)) * 0x9E3779B1u);
    }
}

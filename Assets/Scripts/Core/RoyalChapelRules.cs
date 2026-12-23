using System;

namespace ChessFight.Network
{
    // The Royal Chapel (왕실 예배당, R1131), late obstacle draft Late_3-6_RoyalChapel (slot 5's drafts, after the King's
    // cabinet), a grey box. Three layouts so far:
    //   v1, v2 (12-22)  the user's level design specification v1.0, one straight hall: loft, drums, wax chute, organ pedals,
    //                   giant book, organ pipes, two belfry bridges, altar.
    //   v3 (12-23)      this one. The user brought two courses of their own - the baptismal font's whirlpool and the rose
    //                   window's bridge of light - and asked for a new structure that suits them, keeping, changing or
    //                   dropping the old courses; of the three structures proposed they chose 가 ("가안으로"): the nave
    //                   crossed twice, as an X. Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3 (the user's own words
    //                   in 3.11), PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md (what was built, and why a number is what it is).
    // One way through three rooms:
    //   the baptistery   the entry balcony -> ① the font: two rings of floating candle dishes turning against each other and
    //                    changing places over deadly water, round an angel's fountain that throws whoever stands on it up to
    //                    the north balcony each time the water has taken five; the way across leads to the east landing and
    //                    the stair along the wall -> ② the confessional screen: three revolving drums
    //   the nave         ③ the wax chute, down across the nave to the north-west -> ④ the organ's pipes, climbed up the west
    //                    wall in two stages while they speak in turn -> ⑤ the bridge of light, back across the nave to the
    //                    north-east over the chute: the panes hold only where the rose window's light falls
    //   the belfry       ⑥ the bell bridge: two glass screens, three ropes at each, one of them the true bell's -> ⑦ the altar
    //                    steps under the crown canopy -> the gate
    // Layout, timing and every query the machines, cues, validators and bots ask, worked out from numbers alone, so every PC
    // moves the chapel alike from the shared obstacle clock and the Core tests check it without Unity. This file is the truth.
    //   frame   the section frame: x across (east +), y up, +z north, metres. The entry is (0, 0, 0) in the middle of the 12 m
    //           threshold; the exit (ExitX, ExitY, ExitZ) in the altar's gate, exit yaw 0. Angles on the plan are Unity's yaw:
    //           degrees from north, clockwise from above. What stands across the plan is worked out in a frame of its own
    //           (Turned): the chute, the organ, the bridge of light, the bell bridge.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (where the
    //           dishes start and which of them change places when, each candle beam's drips, which wick burns first, the
    //           shutters' pattern and the way they turn, the true bells) comes from an integer hash of the seed and the part's
    //           own number. What people set off (the drums, the dishes' tilt, the jet, the bells) is state the authority judges and sends
    //           (ISectionNetPart): NetBytes in all. The rest is on the clock, nothing sent.
    // The partials: .Route.cs the layout, the checkpoints, the way and the beats; .Font.cs the font; .Light.cs the rose window
    // and its bridge; .Devices.cs the drums, the wax, the organ and the bells.
    public static partial class RoyalChapelRules
    {
        public enum Cue { Off, Go, Warn, Stop }

        // ------------------------------------------------------------------ frame and the pawn

        public const double Ground = 0, EntryX = 0, StartX = EntryX, StartZ = 3;
        // The pawn (numbers.md and RoyalWardrobeRules, read from the code): run, sprint and how long its breath lasts, its
        // height and hips, its jump and the gaps it clears running and with a dive, the highest lip it walks onto, how steep
        // a floor it walks up.
        public const double RunSpeed = 2.5, SprintSpeed = 3.6, SprintBreath = 8, PawnTall = 1.02, PawnHips = 0.256, BodyHalf = 0.3, JumpRise = 0.87,
                            RunGap = 1.5, DiveGap = 3.4, StepLip = 0.25, WalkSlopeMax = 19.5;
        // On a wall (numbers.md): up and sideways a second; a rook's one climb (a pawn's is longer), what a climb's stage
        // should stay under (80 % of it); how far from the face a climber's hips hang.
        public const double ClimbUp = 1.2, ClimbSide = .9, RookClimb = 6.7, ClimbStageMax = .8 * RookClimb, ClingOut = .45;
        // FallDistanceRespawn: hips this far under the last floor stood on send a pawn back to its checkpoint. A landing
        // faster than KnockSpeed (straight down) knocks it over, and so does a fall of KnockFall; a launch flies on Gravity.
        public const double FallRespawn = 8, KnockSpeed = 9, KnockFall = 4.1, Gravity = 9.81;

        // ------------------------------------------------------------------ the shell

        // The rooms' walls WallThick thick up to a shadowless roof at ShellTop; floors SlabDeep deep; rails RailTall over
        // their floor (a jump rises JumpRise). The entry's threshold EntryHalf either side under its lintel.
        public const double WallThick = 0.6, ShellTop = 30, EntryHalf = 6, EntryLintelY = 7.5, SlabDeep = 1, RailTall = 1.2, RailThick = .3;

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

        // A frame turned on the plan: its origin and its heading (degrees from north, clockwise). `on` runs along the
        // heading, `right` to its right - a Unity transform's local z and x.
        public readonly struct Turned
        {
            public readonly double X, Z, Yaw, Fx, Fz;

            public Turned(double x, double z, double yaw)
            {
                X = x;
                Z = z;
                Yaw = yaw;
                Fx = Sin(yaw);
                Fz = Cos(yaw);
            }

            public void To(double right, double on, out double x, out double z)
            {
                x = X + Fx * on + Fz * right;
                z = Z + Fz * on - Fx * right;
            }

            public void From(double x, double z, out double right, out double on)
            {
                double px = x - X, pz = z - Z;
                on = px * Fx + pz * Fz;
                right = px * Fz - pz * Fx;
            }
        }

        // A time since a phase began, in steps of `step` seconds as one byte (0 .. 255 steps).
        public static int SinceByte(double since, double step) => (int)Math.Max(0, Math.Min(255, Math.Floor(since / step + 1e-9)));
        public static double ByteSince(int code, double step) => (code & 255) * step;

        // The round's seed, a part's own number and a cycle's number into one well-mixed number.
        static uint Mix(int seed, int salt, long n) =>
            SeededSchedule.Hash(SeededSchedule.Hash(seed, salt), unchecked((uint)n) ^ unchecked((uint)(n >> 32)) * 0x9E3779B1u);

        // The same as a share of one, 0 .. 1.
        static double Share(int seed, int salt, long n) => Mix(seed, salt, n) % 10000 / 10000.0;
    }
}

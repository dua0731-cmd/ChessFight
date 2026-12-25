using System;

namespace ChessFight.Network
{
    // The Royal Chapel (왕실 예배당, R1131), late obstacle draft Late_3-6_RoyalChapel (slot 5's drafts, after the King's
    // cabinet). Eight layouts so far:
    //   v1, v2 (12-22)  the user's level design specification v1.0, one straight hall: loft, drums, wax chute, organ pedals,
    //                   giant book, organ pipes, two belfry bridges, altar.
    //   v3 (12-23)      the user brought two courses of their own - the baptismal font's whirlpool and the rose
    //                   window's bridge of light - and asked for a new structure that suits them, keeping, changing or
    //                   dropping the old courses; of the three structures proposed they chose 가 ("가안으로"): the nave
    //                   crossed twice, as an X. Docs/PawnRush/PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3 (the user's own words
    //                   in 3.11), PAWN_RUSH_ROYAL_CHAPEL_DESIGN_v1.0.md (what was built, and why a number is what it is).
    //   v4 (12-23)      Having played v3 the user found the bells hard to make out and dull for a last course, and
    //                   the organ's wall too easy for the upper palace; of what was proposed (3.13) they chose the organ in
    //                   two acts and the swinging censers ("그렇게 지어보고"), and asked for the whole look: no longer grey.
    //   v5 (12-24)      Having played v4: one dive goes all the way down the chute, so its drips might as well not be
    //                   there; nobody can tell what the organ's rising pipes are meant to be; the censers are too easy and do not
    //                   look like censers. Of what was proposed (3.14) the user chose all three first ways ("권장안으로 지어"): the
    //                   votive candles as a pinball table, the organ's three keyboards, the censers as Newton's cradle.
    //   v6 (12-24)      Having opened v5: the way up after the font is too short and nothing but a slope, so the
    //                   angel's fountain, which throws one past it, saves next to nothing. Of what was proposed (3.15) the user
    //                   chose the first ("촛농 물결로"): a great candle that boils over, waves of wax down the stair, giant
    //                   scallop shells to stand in while they pass - and with it a checkpoint at the stair's foot.
    //   v7 (12-24)      the wave higher than the shells, so that it no longer goes through them ("높은 파도로 바꿔").
    //   v8 (12-25)      Having played v7: so much candle wax feels wrong in a chapel, the stair on one side only is
    //                   lopsided, nobody could say why there are three drums, and the censers ought to swing from side to side
    //                   and be leapt as they cross. The user chose the plan as proposed (3.16, "이대로 지어"): a fountain court
    //                   under the open sky before the chapel's front, a third ring round the font, clear water down a stair on
    //                   either side, the three drums as the chapel's doors of which one turns at a time, seven censers crossing.
    //   v9 (12-25)      this one. Having played v8: over the font one shell of the wide ring was enough, the inner rings were never
    //                   needed and everybody went to the right. "물벽으로 고쳐 줘" (3.17): two walls of falling water only the inner
    //                   ring goes round, and a whirl that runs back every 8 to 12 s; the shells no longer go under.
    // One way through three rooms:
    //   the court        the entry balcony -> ① the font: two rings of floating candle dishes turning against each other and
    //                    changing places over deadly water, round them a third of marble shells, all of it turning back every so often;
    //                    two walls of water between the entry and the landings that only the inner ring goes round; in the
    //                    middle an angel's fountain that throws whoever stands on it up to the terrace each time the water has
    //                    taken five; across to the east or the west landing -> the stair along the wall there, from shell to shell
    //                    between the waves out of a great stone jar -> the terrace -> ② the chapel's front: three revolving doors
    //   the nave         ③ the slope of votive candles, down across the nave to the north-west: a pinball table -> ④ the organ: up its
    //                    three keyboards on whichever key sounds, then along its trumpets while they play -> ⑤ the bridge of light,
    //                    back across the nave to the north-east over the slope: the panes hold only where the rose window's light falls
    //   the crossing     ⑥ the censers: seven in a row over the depth, swinging from side to side, leapt as they draw level ->
    //                    ⑦ the altar steps under the crown canopy -> the gate
    // Layout, timing and every query the machines, cues, validators and bots ask, worked out from numbers alone, so every PC
    // moves the chapel alike from the shared obstacle clock and the Core tests check it without Unity. This file is the truth.
    //   frame   the section frame: x across (east +), y up, +z north, metres. The entry is (0, 0, 0) in the middle of the 12 m
    //           threshold; the exit (ExitX, ExitY, ExitZ) in the altar's gate, exit yaw 0. Angles on the plan are Unity's yaw:
    //           degrees from north, clockwise from above. What stands across the plan is worked out in a frame of its own
    //           (Turned): the chute, the organ, the bridge of light, the way over the crossing.
    //   time    `t` is ObstacleClock time at Unix scale; all the maths is in double. What a round's seed changes (where the
    //           dishes start, which of them change places when and when the whirl turns back, which votive candles are missing, the shutters' pattern and the
    //           way they turn, the organ's tunes, the waves', the doors' and the censers' beat) comes from an integer hash of the seed
    //           and the part's own number. What people set off (the dishes' tilt, the jet) is state the authority judges and sends
    //           (ISectionNetPart): NetBytes in all. The rest is on the clock, nothing sent.
    // The partials: .Route.cs the layout, the checkpoints, the way and the beats; .Font.cs the court and the font; .Stair.cs the
    // landings, the stairs and their waves; .Votives.cs the votive candles; .Light.cs the rose window and its bridge; .Organ.cs the
    // organ; .Censers.cs the censers; .Devices.cs the doors.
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
        // A jump (measured on the dishes, 12-23): it falls faster than it rises, FallPull; off a moving floor it lasts some .6 s,
        // over a gap of RunGap at a run.
        public const double FallPull = 12.8, JumpSeconds = .6;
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

using System;

namespace ChessFight.Network
{
    // The Royal Chapel's drums and wax over time (R1131); the font's, the light's, the organ's and the censers' devices have
    // files of their own. Two kinds:
    //   on the clock   the wax drips and the hot wicks (and the dishes' ways, the shutters, the organ, the censers): a pure
    //                  function of the shared obstacle clock and the round's seed, the same on every PC with nothing sent.
    //   set off        the drums start because someone kneels: the authority judges and sends each one's phase and the time
    //                  since it began in two bytes (Code0/SinceCode); every PC moves the pieces from those (the functions
    //                  below). The dishes' lean is a byte each, the angel's jet two (.Font.cs).
    //   v4 (12-23) drops the true and cracked bells, their ropes and glass, and the wall of speaking pipes.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the state bytes

        // Byte 0: the phase (3 bits) and a flag (a drum's facing); byte 1: the time since the phase began in NetStep steps
        // (every timed phase is shorter than 255 steps).
        public const double NetStep = .02;
        public const int NetBytes = 2 * DrumCount + DishCount + 2;

        public static int Code0(int phase, int flag) => (phase & 7) | (flag & 1) << 3;
        public static int CodePhase(int code0) => code0 & 7;
        public static int CodeFlag(int code0) => code0 >> 3 & 1;
        public static int SinceCode(double since) => SinceByte(since, NetStep);
        public static double CodeSince(int code1) => ByteSince(code1, NetStep);
        public static double MaxTimedPhase => Math.Max(DrumTurnSeconds, Math.Max(DrumWarnSeconds, DrumEjectSeconds));

        // ------------------------------------------------------------------ ② the confessional drums

        // At rest (Idle) the compartment facing the loft takes whoever walks in; whoever kneels on its cushion starts the
        // drum: Warn (its lamp blinks, the others can still jump out or be shoved out), then it turns half round (its rotor
        // rides everyone on its floor), then Eject: whoever is in the compartment now facing the porch is sent out onto the
        // porch with a small hop (no knockdown), and the drum rests with its other compartment facing the loft.
        // (Spec: Telegraph 0.5, Rotating 1.0 s, Eject + Cooldown 0.3 s, eject v_z 2.5. The half turn here is 1.6 s: at
        // 1.0 s the floor's rim would run past 11 m/s.)
        public const int DrumIdle = 0, DrumWarn = 1, DrumTurning = 2, DrumEject = 3;
        public const double DrumWarnSeconds = .5, DrumTurnSeconds = 1.6, DrumEjectSeconds = .3, DrumEjectUp = 2.2, DrumEjectForward = 3.0;

        public static double DrumPhaseSeconds(int phase) =>
            phase == DrumWarn ? DrumWarnSeconds : phase == DrumTurning ? DrumTurnSeconds : phase == DrumEject ? DrumEjectSeconds : double.PositiveInfinity;

        public static int DrumNext(int phase) => phase == DrumWarn ? DrumTurning : phase == DrumTurning ? DrumEject : DrumIdle;

        // The rotor's turn in degrees about +y. `facing` is which compartment faces the loft (it flips when a turn ends).
        public static double DrumAngle(int facing, int phase, double since)
        {
            double basis = 180 * (facing & 1);
            return phase == DrumTurning ? basis + 180 * Smooth(since / DrumTurnSeconds) : basis;
        }

        // Degrees a second the rotor turns at.
        public static double DrumRate(int phase, double since) => phase == DrumTurning ? 180 * SmoothRate(since / DrumTurnSeconds) / DrumTurnSeconds : 0;

        // The fastest the floor's rim moves, m/s.
        public static double DrumRimSpeed => 1.5 * Math.PI / DrumTurnSeconds * DrumRadius;

        public static Cue DrumCue(int phase) => phase == DrumIdle ? Cue.Go : phase == DrumWarn ? Cue.Warn : Cue.Stop;

        // ------------------------------------------------------------------ ③ the wax drips

        // Over the chute and its foot hang BeamCount candle beams BeamOn metres down it (ChuteFrame), each with CandleCount
        // candles across, BeamOver over the wax - the two that hang under the bridge of light lower, from its frame. Every
        // DripPeriod one candle of each beam lets fall a drop of wax: its ring shows DripWarn before, round where it lands;
        // whoever is in the ring when it lands loses footing DripStagger and is pushed a little on (IStatusReceiver.Stagger: on
        // its feet, but no moving). Each beam's beat and the candle of each drop come from the round's seed.
        public const int BeamCount = 6, CandleCount = 5;
        public static readonly double[] BeamOn = { 3.5, 7.5, 11.5, 15.5, 19.5, 26.5 }, BeamOver = { 6.5, 6.5, 6.5, 4.6, 4.6, 6.5 }, CandleX = { -3.6, -1.8, 0, 1.8, 3.6 };
        public const double DripPeriod = 3.2, DripWarn = .7, DripRadius = 1.6, DripStagger = 1.2, DripPush = 1.2, DripSplash = .6, BeamReach = 5.1;
        const int DripSalt = 0x5C1, CandleSalt = 0x5C2, WickSalt = 0x5C3;

        public static double BeamY(int beam) => ChuteY(BeamOn[beam]) + BeamOver[beam];

        // Whether a beam hangs under the bridge of light (from its frame, not from the roof).
        public static bool BeamUnderLight(int beam)
        {
            ChuteFrame.To(0, BeamOn[beam], out double x, out double z);
            LightFrame.From(x, z, out double d, out _);
            return Math.Abs(d) < LightHalf;
        }

        public static double DripOffset(int seed, int beam) => Share(seed, DripSalt, beam) * DripPeriod;

        // The beam's drop that landed last at or before t (its number), and when one lands.
        public static long DripCycle(double t, int seed, int beam) => (long)Math.Floor((t - DripOffset(seed, beam)) / DripPeriod);
        public static double DripLands(long cycle, int seed, int beam) => cycle * DripPeriod + DripOffset(seed, beam);
        public static int DripCandle(int seed, int beam, long cycle) => (int)(Mix(seed, CandleSalt, beam * 100003L + cycle) % CandleCount);

        // Seconds until the beam's next drop lands (0 .. DripPeriod], and its candle.
        public static double DripUntil(double t, int seed, int beam, out int candle)
        {
            long c = DripCycle(t, seed, beam) + 1;
            candle = DripCandle(seed, beam, c);
            return DripLands(c, seed, beam) - t;
        }

        // A candle's cue: Warn while its drop is coming (the ring), Stop a moment after it landed (the splash), Off.
        public static Cue DripCue(double t, int seed, int beam, int candle)
        {
            if (DripUntil(t, seed, beam, out int next) <= DripWarn && next == candle) return Cue.Warn;
            long last = DripCycle(t, seed, beam);
            return t - DripLands(last, seed, beam) < DripSplash && DripCandle(seed, beam, last) == candle ? Cue.Stop : Cue.Off;
        }

        // Where the falling drop is: 1 at its candle, 0 on the floor (it falls through the warning).
        public static double DripHeight(double until) => until >= DripWarn ? 1 : 1 - (1 - until / DripWarn) * (1 - until / DripWarn);

        // ------------------------------------------------------------------ ③ the hot wicks

        // Two wicks stand up out of the wax (WickX to the right, WickOn down the chute), WickBurn each by turns, which first
        // from the seed. A lit one throws whoever steps on it on down the chute (WickUp, WickForward; no knockdown) over the
        // next beam's drips; WickWarn before it lights its lamp blinks.
        public const int WickCount = 2;
        public static readonly double[] WickX = { -2.2, 2.2 }, WickOn = { 6, 13.5 };
        public const double WickRadius = .8, WickBurn = 4, WickWarn = .6, WickUp = 3.2, WickForward = 7.5, WickRest = 1;

        public static int WickFirst(int seed) => (int)(Mix(seed, WickSalt, 0) & 1);

        public static bool WickLit(double t, int seed, int wick) => (Wrap(t, 2 * WickBurn) < WickBurn ? WickFirst(seed) : 1 - WickFirst(seed)) == wick;

        public static Cue WickCue(double t, int seed, int wick) =>
            WickLit(t, seed, wick) ? Cue.Go : WickBurn - Wrap(t, WickBurn) <= WickWarn ? Cue.Warn : Cue.Off;

        // Where a pawn thrown from a wick comes down on the chute (its hips over the floor again), how fast it falls then,
        // and when: stepped on the chute's slope.
        public static double WickLanding(int wick, out double landOn, out double fallSpeed)
        {
            double z0 = WickOn[wick], y0 = ChuteY(z0) + PawnHips, t = 0, step = .001;
            while (t < 5)
            {
                t += step;
                double y = y0 + WickUp * t - Gravity / 2 * t * t, z = z0 + WickForward * t;
                if (WickUp - Gravity * t < 0 && y <= ChuteY(z) + PawnHips) break;
            }
            landOn = z0 + WickForward * t;
            fallSpeed = Gravity * t - WickUp;
            return t;
        }
    }
}

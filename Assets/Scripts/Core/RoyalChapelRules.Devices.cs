using System;

namespace ChessFight.Network
{
    // The Royal Chapel's drums over time (R1131), and what is sent; the font's, the votive candles', the organ's, the light's and the
    // censers' devices have files of their own. Two kinds:
    //   on the clock   the dishes' ways, the shutters, the organ, the censers: a pure function of the shared obstacle clock and
    //                  the round's seed, the same on every PC with nothing sent (which votive candles are missing: the seed's).
    //   set off        the drums start because someone kneels: the authority judges and sends each one's phase and the time
    //                  since it began in two bytes (Code0/SinceCode); every PC moves the pieces from those (the functions
    //                  below). The dishes' lean is a byte each, the angel's jet two (.Font.cs).
    //   v4 (12-23) dropped the true and cracked bells, their ropes and glass, and the wall of speaking pipes; v5 (12-24) the wax
    //   drips and the hot wicks, the rising pipes and the two lines of swinging plates.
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
    }
}

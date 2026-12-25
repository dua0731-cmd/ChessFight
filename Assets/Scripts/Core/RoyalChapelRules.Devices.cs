using System;

namespace ChessFight.Network
{
    // The chapel's three doors over time (R1186), and what is sent; the font's, the stairs', the votive candles', the organ's, the light's
    // and the censers' devices have files of their own. Two kinds:
    //   on the clock   the dishes' ways, the waves, the doors, the shutters, the organ, the censers: a pure function of the shared
    //                  obstacle clock and the round's seed, the same on every PC with nothing sent (which votive candles are missing: the
    //                  seed's).
    //   set off        what the pawns do: the dishes' lean, a byte each, and the angel's jet, two (.Font.cs): the authority judges and
    //                  sends them.
    //   v4 (12-23) dropped the true and cracked bells, their ropes and glass, and the wall of speaking pipes; v5 (12-24) the wax
    //   drips and the hot wicks, the rising pipes and the two lines of swinging plates; v8 (12-25) the drums' cushions (whoever knelt on
    //   one turned it, and all three stood ready at any time: "3개나 만들었냐고 물어보면 달리 할 말이 없다고 느껴져"), the great candle
    //   and the censers' cradle.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the state bytes

        // A time since a phase began, in NetStep steps (every timed phase is shorter than 255 of them).
        public const double NetStep = .02;
        public const int NetBytes = DishCount + 2;

        public static int SinceCode(double since) => SinceByte(since, NetStep);
        public static double CodeSince(int code1) => ByteSince(code1, NetStep);

        // ------------------------------------------------------------------ ② the chapel's doors

        // Three revolving doors (DrumX, .Route.cs), each two compartments back to back. Over each hangs a bowl that fills with water, and
        // the door whose bowl is full makes half a turn: whoever stands in the compartment towards the court comes out in the chapel, and
        // whoever dawdles in the other one is carried back out. Every DoorEvery one of them turns, in the order left, middle, right,
        // middle: the middle one twice as often, but between both stairs' heads; the outer ones seldom, but emptier. That is what three
        // of them are for. One may step in at any time but while it turns (its shell shuts it then); it takes DrumTurnSeconds.
        //   Its lamp: green while it turns, amber when it is the next one, dark otherwise.
        public const double DoorEvery = 2.8, DrumTurnSeconds = 1.6;
        const int DoorSalt = 0x5C1, DoorSlots = 4;
        static readonly int[] doorOrder = { 0, 1, 2, 1 };

        public static double DoorRound => DoorEvery * DoorSlots;

        // Which door's go it is, counted from the clock's 0, and for how long it has been.
        public static long DoorGo(double t, int seed, out double into)
        {
            double at = t / DoorEvery + Share(seed, DoorSalt, 0) * DoorSlots;
            long go = (long)Math.Floor(at);
            into = (at - go) * DoorEvery;
            return go;
        }

        public static int DoorOf(long go) => doorOrder[(int)((go % DoorSlots + DoorSlots) % DoorSlots)];

        // The rotor's turn in degrees about +y: 0 or 180 at rest.
        public static double DrumAngle(double t, int seed, int k)
        {
            long go = DoorGo(t, seed, out double into);
            // How often it has turned before this go: once a round, the middle one twice (go 1 and go 3 of every four).
            long round = (go - ((go % DoorSlots + DoorSlots) % DoorSlots)) / DoorSlots;
            long turns = k == 1 ? 2 * round : round;
            for (long g = round * DoorSlots; g < go; g++) if (DoorOf(g) == k) turns++;
            return 180 * (turns & 1) + (DoorOf(go) == k ? 180 * Smooth(into / DrumTurnSeconds) : 0);
        }

        public static bool DrumTurns(double t, int seed, int k) => DoorOf(DoorGo(t, seed, out double into)) == k && into < DrumTurnSeconds;

        // Seconds until it next begins to turn, and since it last did.
        public static double DrumUntil(double t, int seed, int k)
        {
            long go = DoorGo(t, seed, out double into);
            for (int n = 1; ; n++) if (DoorOf(go + n) == k) return n * DoorEvery - into;
        }

        public static double DrumSince(double t, int seed, int k)
        {
            long go = DoorGo(t, seed, out double into);
            for (int n = 0; ; n++) if (DoorOf(go - n) == k) return n * DoorEvery + into;
        }

        // How full the bowl over it is (0 .. 1): it pours out over the wheel while the door turns, and is full again as the next turn begins.
        public static double DrumFull(double t, int seed, int k)
        {
            double since = DrumSince(t, seed, k), until = DrumUntil(t, seed, k);
            return since < DrumTurnSeconds ? 1 - Smooth(since / DrumTurnSeconds) : Clamp01((since - DrumTurnSeconds) / (since + until - DrumTurnSeconds));
        }

        // The fastest the floor's rim moves, m/s.
        public static double DrumRimSpeed => 1.5 * Math.PI / DrumTurnSeconds * DrumRadius;

        public static Cue DrumCue(double t, int seed, int k)
        {
            long go = DoorGo(t, seed, out double into);
            return DoorOf(go) == k && into < DrumTurnSeconds ? Cue.Go : DoorOf(go + 1) == k ? Cue.Warn : Cue.Off;
        }
    }
}

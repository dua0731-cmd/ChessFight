using System;

namespace ChessFight.Network
{
    // ④ The organ on the nave's west wall, in two acts (R1131 v4, 12-23). The user on the wall of speaking pipes it replaces:
    // "그냥 위험한 벽을 그때그때 피해서 벽을 오르기만 하는 구조인 게 윗궁이라는 … 난이도가 높아야 되는 맵으로서는 조금
    // 부족하지 않나"; the two acts were proposed (proposal 3.13) and chosen ("그렇게 지어보고").
    //   act 1, the rising pipes   three ranks of square wooden pipes, one behind the other, each sliding up and down PipeLift:
    //                             a rank's highest is the next one's lowest. Nothing here is climbed: one rides a pipe up and
    //                             steps over onto the pipe behind that has just come down. At its top a pipe speaks, and its
    //                             breath throws whoever still stands on it back off the front; then it sinks.
    //   act 2, the trumpets       from the organ's ledge south to the west gallery, TrumpetCount trumpets stick out of the case
    //                             over the pit, each a step higher: one jumps from one to the next. The organ plays a score
    //                             on them: a trumpet trembles TrumpetWarn, then blares and throws whoever stands on it off.
    // All of it is the shared clock's and the seed's: nothing is sent.
    //   OrganFrame: `on` into the case from the front of the first rank, `right` north along it.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ act 1's place

        public const double OrganX = -20, OrganZ = 86.6;
        public static readonly Turned OrganFrame = new Turned(OrganX, OrganZ, -90);
        // Ranks PipeDeep deep each: PipeWide wide pipes, PipeColumns of them, the second rank's half a pipe across, so that
        // each pipe's back touches two of the next rank's. PipeGap between neighbours: a pawn's hand does not fit in it.
        public const int PipeRanks = 3, PipeCount = 11;
        public static readonly int[] PipeColumns = { 4, 3, 4 };
        public const double PipeWide = 2.4, PipeDeep = 2.2, PipeGap = .06, PipeLift = 2.65, PipeLow = NaveY + .1, PipeFoot = NaveY - 2.7;
        public static double PipesHalf => PipeWide * PipeColumns[0] / 2;
        // The ledge behind the last rank as high as that rank goes, LedgeDeep to the wall, and along the pipes' south side
        // LedgeWalk wide out over the whole front: from there one looks down the trumpets.
        public const double LedgeY = PipeLow + PipeRanks * PipeLift, LedgeDeep = 2.4, LedgeWalk = 1.5;
        public static double LedgeOn => PipeRanks * PipeDeep;
        public static double LedgeSouth => OrganZ - PipesHalf - LedgeWalk;

        public static int PipeIndex(int rank, int column) => column + (rank > 0 ? PipeColumns[0] : 0) + (rank > 1 ? PipeColumns[1] : 0);
        public static int PipeRank(int pipe) => pipe < PipeColumns[0] ? 0 : pipe < PipeColumns[0] + PipeColumns[1] ? 1 : 2;
        public static int PipeColumn(int pipe) => pipe - PipeIndex(PipeRank(pipe), 0);
        public static double PipeX(int rank, int column) => (column - (PipeColumns[rank] - 1) * .5) * PipeWide;
        public static double PipeOn(int rank) => (rank + .5) * PipeDeep;
        public static double PipeLowY(int rank) => PipeLow + rank * PipeLift;

        // The pipe a point of the front (right, on) lies over, or -1.
        public static int PipeAt(double right, double on)
        {
            int rank = (int)Math.Floor(on / PipeDeep);
            if (rank < 0 || rank >= PipeRanks) return -1;
            int column = (int)Math.Floor(right / PipeWide + PipeColumns[rank] * .5);
            return column < 0 || column >= PipeColumns[rank] ? -1 : PipeIndex(rank, column);
        }

        // ------------------------------------------------------------------ act 1's tune

        // A pipe's round, PipePeriod: down PipeRest, up in PipeRise, up there PipeHold - its last PipeWarn its lip blinks, and in
        // the last PipeBlow of that it blows - and down again in PipeSink.
        public const double PipeRest = 1.3, PipeRise = 1.7, PipeHold = 1.4, PipeSink = 1.6, PipePeriod = PipeRest + PipeRise + PipeHold + PipeSink, PipeWarn = .8, PipeBlow = .2;
        // Its breath: back off the front and up, no knockdown.
        public const double PipeBack = 3.4, PipeUp = 3.2;
        // The next rank's pipe comes to rest PipeLate after the one before it has come up.
        public const double PipeLate = .1;
        const int PipeSalt = 0x5C8;

        // When each pipe comes down to rest, seconds into the round, by seed. The first rank comes down by turns, every other pipe
        // half a round apart. Behind it each pipe of the next rank waits for one of the two it touches; three pipes cannot wait for
        // four, so one pipe of the first rank leads nowhere (its rider sees both pipes behind it up, and is blown back to the
        // floor), and one of the last rank's four waits for nobody.
        static double[] PipeTimes(int seed)
        {
            uint h = Mix(seed, PipeSalt, 0);
            int alone = (int)(h & 3), spare = (int)(h >> 2 & 3), first = (int)(h >> 4 & 1);
            var at = new double[PipeCount];
            const double next = PipeRest + PipeRise + PipeLate;
            for (int c = 0; c < 4; c++) at[c] = (c + first & 1) * PipePeriod / 2;
            for (int j = 0; j < 3; j++) at[4 + j] = Wrap(at[j < alone ? j : j + 1] + next, PipePeriod);
            for (int k = 0; k < 4; k++) at[7 + k] = Wrap((k == spare ? at[4 + Math.Min(k, 2)] + PipePeriod / 2 : at[4 + (k < spare ? k : k - 1)]) + next, PipePeriod);
            return at;
        }

        static double[] pipeTimes;
        static int pipeSeed = int.MinValue;

        // Seconds since the pipe last came to rest, 0 .. PipePeriod.
        public static double PipeSince(double t, int seed, int pipe)
        {
            if (pipeTimes == null || pipeSeed != seed)
            {
                pipeTimes = PipeTimes(seed);
                pipeSeed = seed;
            }
            return Wrap(t + Share(seed, PipeSalt, 1) * PipePeriod - pipeTimes[pipe], PipePeriod);
        }

        // How far up it is, 0 .. 1.
        public static double PipeRaised(double since) =>
            since < PipeRest ? 0 : since < PipeRest + PipeRise ? Smooth((since - PipeRest) / PipeRise) : since < PipePeriod - PipeSink ? 1 : 1 - Smooth((since - PipePeriod + PipeSink) / PipeSink);

        public static double PipeTop(double t, int seed, int pipe) => PipeLowY(PipeRank(pipe)) + PipeLift * PipeRaised(PipeSince(t, seed, pipe));

        public static bool PipeBlows(double since) => since >= PipePeriod - PipeSink - PipeBlow && since < PipePeriod - PipeSink;
        // Its round's number (a pawn is blown off once a round).
        public static long PipeRound(double t, int seed, int pipe) => (long)Math.Round((t + Share(seed, PipeSalt, 1) * PipePeriod - PipeSince(t, seed, pipe)) * 1000);

        // Its lip: green while it rests and takes riders, amber before it blows, red as it does and while it sinks.
        public static Cue PipeCue(double since)
        {
            double top = PipePeriod - PipeSink;
            return since < PipeRest ? Cue.Go : since < top - PipeWarn ? Cue.Off : since < top - PipeBlow ? Cue.Warn : Cue.Stop;
        }

        // ------------------------------------------------------------------ act 2's place

        // The trumpets out of the case from TrumpetX0 to TrumpetEnd (section x; each one TrumpetShort shorter than the one before,
        // so that nobody leaps from the last round the grille), TrumpetWide across the way, TrumpetGap apart, the first (0) next
        // to the ledge's south edge, the last next to the west gallery's north end (GalleryZ1); each TrumpetStep higher than the
        // one before, the gallery as much again.
        public const int TrumpetCount = 6;
        public const double TrumpetX0 = NaveX0 + 1.6, TrumpetX1 = -22.6, TrumpetShort = .28, TrumpetWide = 1.15, TrumpetThick = .35;
        public static double TrumpetEnd(int k) => TrumpetX1 - k * TrumpetShort;
        public static double TrumpetGap => (LedgeSouth - GalleryZ1 - TrumpetCount * TrumpetWide) / (TrumpetCount + 1);
        public static double TrumpetStep => (GalleryY - LedgeY) / (TrumpetCount + 1);
        public static double TrumpetZ(int k) => LedgeSouth - (k + 1) * TrumpetGap - (k + .5) * TrumpetWide;
        public static double TrumpetTop(int k) => LedgeY + (k + 1) * TrumpetStep;
        // The pit under them: whoever comes down to PitTop goes back at once. The forecourt's west wall stands at PitX1.
        public const double PitTop = .5, PitX1 = -20.8;
        // A grille between the last trumpet and the bridge of light: nobody leaps over to the lattice past the gallery.
        public const double GrilleZ0 = GalleryZ1 + .05, GrilleZ1 = GalleryZ1 + .55, GrilleX1 = -21.4, GrilleTop = 12;

        // The trumpet whose top a z lies over, or -1.
        public static int TrumpetAt(double z)
        {
            for (int k = 0; k < TrumpetCount; k++)
                if (Math.Abs(z - TrumpetZ(k)) <= TrumpetWide / 2) return k;
            return -1;
        }

        // ------------------------------------------------------------------ act 2's score

        // Four scores of ScoreBeats beats, one or two trumpets a beat, round and round, which one and from where by the seed.
        // Every score was looked for (12-23) by running over it from sixty moments: whoever looks at what trembles now crosses in
        // some eight seconds, falling one time in ten; whoever only runs falls five times before he is over.
        static readonly int[][][] Scores =
        {
            new[] { new[] { 1 }, new[] { 4 }, new[] { 2, 3 }, new[] { 0, 4 }, new[] { 3 }, new[] { 5 }, new[] { 0 }, new[] { 3, 5 } },
            new[] { new[] { 2, 3 }, new[] { 1, 4 }, new[] { 0, 5 }, new[] { 2 }, new[] { 0, 4 }, new[] { 3 }, new[] { 1, 5 }, new[] { 0, 4 } },
            new[] { new[] { 0 }, new[] { 4 }, new[] { 1, 3 }, new[] { 0, 4 }, new[] { 2, 5 }, new[] { 1, 3 }, new[] { 0 }, new[] { 3, 5 } },
            new[] { new[] { 0, 4 }, new[] { 5 }, new[] { 0, 4 }, new[] { 2 }, new[] { 1, 3 }, new[] { 0, 2 }, new[] { 4 }, new[] { 1 } },
        };
        public const int ScoreBeats = 8;
        public const double ScoreBeat = .8, ScoreSeconds = ScoreBeats * ScoreBeat, TrumpetWarn = .9, TrumpetBlast = .45;
        // The blast: out along the trumpet, over the pit, and up; no knockdown.
        public const double BlastOut = 4.5, BlastUp = 3.5;
        const int ScoreSalt = 0x5C9;

        public static int ScoreCount => Scores.Length;
        public static int ScoreOf(int seed) => (int)(Mix(seed, ScoreSalt, 0) % (uint)Scores.Length);
        public static bool Plays(int score, int beat, int trumpet) => Array.IndexOf(Scores[score][(beat % ScoreBeats + ScoreBeats) % ScoreBeats], trumpet) >= 0;
        static double ScoreTime(double t, int seed) => t + Share(seed, ScoreSalt, 1) * ScoreSeconds;

        // Seconds until the trumpet blares next, 0 while it does.
        public static double TrumpetUntil(double t, int seed, int trumpet)
        {
            double at = Wrap(ScoreTime(t, seed), ScoreSeconds);
            int score = ScoreOf(seed), beat = Math.Min(ScoreBeats - 1, (int)Math.Floor(at / ScoreBeat));
            double into = at - beat * ScoreBeat;
            if (into < TrumpetBlast && Plays(score, beat, trumpet)) return 0;
            for (int i = 1; i <= ScoreBeats; i++)
                if (Plays(score, beat + i, trumpet)) return i * ScoreBeat - into;
            return ScoreSeconds;
        }

        public static bool TrumpetBlares(double t, int seed, int trumpet) => TrumpetUntil(t, seed, trumpet) <= 0;
        // The beat's number since the clock's 0 (a pawn is thrown once a blast).
        public static long TrumpetBeat(double t, int seed) => (long)Math.Floor(ScoreTime(t, seed) / ScoreBeat);

        public static Cue TrumpetCue(double t, int seed, int trumpet)
        {
            double until = TrumpetUntil(t, seed, trumpet);
            return until <= 0 ? Cue.Stop : until <= TrumpetWarn ? Cue.Warn : Cue.Off;
        }

        // How hard it trembles, 0 .. 1: more and more until it blares.
        public static double TrumpetTremble(double t, int seed, int trumpet)
        {
            double until = TrumpetUntil(t, seed, trumpet);
            return until <= 0 ? 1 : until > TrumpetWarn ? 0 : .25 + .75 * (1 - until / TrumpetWarn);
        }
    }
}

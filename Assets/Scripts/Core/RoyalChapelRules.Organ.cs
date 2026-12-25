using System;

namespace ChessFight.Network
{
    // ④ The organ on the nave's west wall, in two acts (R1186 v4, 12-23; act 1 made anew in v5, 12-24). The user on v4's first act,
    // eleven wooden pipes rising and sinking: "이 계단같이 생긴 이 구간이 대체 뭘 나타내고 싶은 건지 모르겠어"; of what was proposed
    // (3.14) they chose the thing everybody knows an organ by ("권장안으로 지어"):
    //   act 1, the keyboards     KeyboardCount keyboards, each above and behind the one before, as at an organist's bench: KeyCount
    //                            white keys each, black ones on five of them. The organ plays by itself. A key that sounds goes down
    //                            as far as the keyboard below; whoever steps onto it there rides up with it. Nothing here throws:
    //                            one is only shoved off it, a tier down.
    //   act 2, the trumpets      from the organ's ledge south to the west gallery, TrumpetCount trumpets stick out of the case
    //                            over the pit, each a step higher: one jumps from one to the next. The organ plays a score
    //                            on them: a trumpet trembles TrumpetWarn, then blares and throws whoever stands on it off.
    // All of it is the shared clock's and the seed's: nothing is sent.
    //   OrganFrame: `on` into the case from the front of the lowest keyboard, `right` north along it: its keys go up from left to
    //   right.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ act 1's place

        public const double OrganX = -18.2, OrganZ = 92.3;
        public static readonly Turned OrganFrame = new Turned(OrganX, OrganZ, -90);
        // A keyboard every KeyDeep: KeyCount keys KeyWide wide and KeyLong deep, KeyGap between neighbours (a pawn's hand does not
        // fit in it). At rest the lowest one's tops lie KeyLift over KeyLow, a step over the floor; every next keyboard KeyLift
        // higher. A key goes down KeyLift: level with the keyboard before it. Under its top it is a tall wooden body, KeyFoot deep.
        // Behind the keys, KeySlip deep up to the next keyboard's front, lies a strip that never moves, level with them at rest -
        // the strip of felt behind a real organ's keys. There one waits for the next keyboard's key (12-24: bots that waited on
        // the keys themselves went down with them again and again, three times the seconds meant).
        public const int KeyboardCount = 3, KeyCount = 8, AllKeys = KeyboardCount * KeyCount;
        public const double KeyWide = 1.2, KeyDeep = 3, KeySlip = .7, KeyLong = KeyDeep - KeySlip, KeyGap = .06, KeyLift = 2.65, KeyLow = NaveY + .1, KeyFoot = NaveY - 2.7, OrganHalf = KeyWide * KeyCount / 2;
        // The black keys: on the right of the white keys that have one, at the back, no higher than a pawn steps by itself.
        public const double BlackWide = .5, BlackDeep = 1.3, BlackTall = .24;
        public static bool KeyBlack(int key) => key == 0 || key == 1 || key == 3 || key == 4 || key == 5;
        // The ledge behind the last keyboard, level with it, its strip and LedgeDeep more to the wall; along the keyboards' south side, from WalkOn,
        // a walk LedgeWalk wide as high as the ledge: from there one looks down the trumpets.
        public const double LedgeY = KeyLow + KeyboardCount * KeyLift, LedgeOn = KeyboardCount * KeyDeep, LedgeDeep = 1.8, LedgeWalk = 1.5, WalkOn = 1.8;
        public static double LedgeSouth => OrganZ - OrganHalf - LedgeWalk;

        public static int KeyIndex(int board, int key) => board * KeyCount + key;
        public static int KeyBoard(int index) => index / KeyCount;
        public static int KeyPlace(int index) => index % KeyCount;
        public static double KeyX(int key) => (key + .5) * KeyWide - OrganHalf;
        // The middle of a keyboard's keys, and where the strip behind them begins.
        public static double KeyOn(int board) => board * KeyDeep + KeyLong / 2;
        public static double StripOn(int board) => board * KeyDeep + KeyLong;
        // Where a keyboard's keys go down to, and where they rest.
        public static double KeyLowY(int board) => KeyLow + board * KeyLift;
        public static double KeyRestY(int board) => KeyLow + (board + 1) * KeyLift;

        // The key a point of the front (right, on) lies over, or -1: beside them, or on a strip.
        public static int KeyAt(double right, double on)
        {
            int board = (int)Math.Floor(on / KeyDeep), key = (int)Math.Floor((right + OrganHalf) / KeyWide);
            return board < 0 || board >= KeyboardCount || on > StripOn(board) || key < 0 || key >= KeyCount ? -1 : KeyIndex(board, key);
        }

        // ------------------------------------------------------------------ act 1's tune

        // One key of a keyboard sounds at a time: it goes down in KeySink, stays down KeyStay (the higher the keyboard, the
        // quicker its tune) and comes up in KeyRise; as it leaves, the next one goes down. KeyGlow before that the next one lights
        // up: one is told where to be while the last one is still down.
        public const double KeySink = .3, KeyRise = 1.2;
        public static readonly double[] KeyStay = { 1.25, 1, .8 }, KeyGlow = { .8, .7, .6 };
        public static double KeyBeat(int board) => KeySink + KeyStay[board];
        // Loops of TuneNotes notes, read from left to right or mirrored: a key is never more than three from the last one, comes back after
        // two others at the soonest (it has come up by then), and within five notes both ends of the keyboard have their turn.
        static readonly int[][] Tunes =
        {
            new[] { 2, 3, 6, 4, 7, 5, 2, 0, 1, 3, 5, 4 },
            new[] { 1, 4, 6, 5, 3, 2, 4, 7, 5, 3, 0, 2 },
            new[] { 6, 4, 1, 0, 2, 5, 7, 6, 4, 2, 3, 5 },
            new[] { 6, 4, 2, 0, 1, 4, 3, 5, 7, 6, 3, 5 },
        };
        public const int TuneNotes = 12;
        const int KeySalt = 0x5C8;

        public static int TuneCount => Tunes.Length * 2;
        // Each keyboard's own tune, no two alike.
        public static int TuneOf(int seed, int board) => (int)((Mix(seed, KeySalt, 0) + (uint)board * 3) % (uint)TuneCount);
        // Note n of a keyboard: its key.
        public static int TuneKey(int seed, int board, long n)
        {
            int tune = TuneOf(seed, board), key = Tunes[tune / 2][(int)(((n % TuneNotes) + TuneNotes) % TuneNotes)];
            return (tune & 1) == 0 ? key : KeyCount - 1 - key;
        }

        // The note a keyboard plays at t, and how long ago its key began to go down.
        public static long KeyNote(double t, int seed, int board, out double into)
        {
            double beat = KeyBeat(board), at = t + Share(seed, KeySalt, 1 + board) * beat * TuneNotes;
            double n = Math.Floor(at / beat);
            into = at - n * beat;
            return (long)n;
        }

        // How far up a key is, 0 .. 1, `since` seconds after it began to go down. It is quick to go up and slow to stop: a rider keeps
        // his feet (no more than 6 m/s2 less than he weighs).
        public static double KeyRaised(double since, int board)
        {
            if (since < 0) return 1;
            if (since < KeySink) return 1 - Smooth(since / KeySink);
            double u = (since - KeyBeat(board)) / KeyRise;
            return u <= 0 ? 0 : u >= 1 ? 1 : u < KeyHaste ? u * u / KeyHaste : 1 - (1 - u) * (1 - u) / (1 - KeyHaste);
        }
        const double KeyHaste = .35;

        // Seconds since the key last began to go down; what sounds longer ago than its way back up counts as up.
        public static double KeySince(double t, int seed, int index)
        {
            int board = KeyBoard(index), key = KeyPlace(index);
            long n = KeyNote(t, seed, board, out double into);
            for (int back = 0; back < 3; back++)
                if (TuneKey(seed, board, n - back) == key) return into + back * KeyBeat(board);
            return double.PositiveInfinity;
        }

        public static double KeyTop(double t, int seed, int index)
        {
            int board = KeyBoard(index);
            return KeyLowY(board) + KeyLift * KeyRaised(KeySince(t, seed, index), board);
        }

        // What a key says: Go (green) as soon as it is nearly down and as long as it stays there, Warn (amber) before it goes down.
        public static Cue KeyCue(double t, int seed, int index)
        {
            int board = KeyBoard(index);
            double since = KeySince(t, seed, index);
            if (since >= KeySink * .8 && since < KeyBeat(board)) return Cue.Go;
            long n = KeyNote(t, seed, board, out double into);
            return KeyBeat(board) - into <= KeyGlow[board] && TuneKey(seed, board, n + 1) == KeyPlace(index) ? Cue.Warn : Cue.Off;
        }

        // Whether any keyboard's key in this place sounds now: its pipe over the keyboards lights up.
        public static bool PipeSounds(double t, int seed, int place)
        {
            for (int board = 0; board < KeyboardCount; board++)
                if (KeyCue(t, seed, KeyIndex(board, place)) == Cue.Go) return true;
            return false;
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

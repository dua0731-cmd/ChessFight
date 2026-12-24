using System;

namespace ChessFight.Network
{
    // ⑤ The rose window and its bridge of light (회전 장미창 & 실체화되는 스테인드글라스 빛다리, R1131 v3, 12-23) - the user's
    // second course (their words: PAWN_RUSH_ROYAL_CHAPEL_PROPOSAL.md 3.11). What is theirs: a giant rose window behind a
    // bronze wheel of shutters; across the deep nave a lattice of lozenges at 45 degrees, empty; the sun through the window
    // sweeps it, and where it falls the panes are stained glass one runs on, and when a shutter's shadow comes over one it
    // cracks CrackSeconds and is gone; one looks up, reads the wheel and runs with the light; four shutter patterns; nothing
    // sent.
    // What we fitted (proposal 3.4): the window hangs on the wall beyond the bridge's far end, not on the near side wall as in
    // the picture - there it stands straight ahead of a runner all the way (on the near wall it is 61 degrees to the side at
    // the start and behind him from the middle on). And the window's small middle rose has no shutter over it, so the panes
    // under it always hold: an island half way, with a checkpoint.
    //   The sun is low: its light comes through the window parallel, straight back down the bridge, SunSlope down for a metre
    //   along. So every petal of the window throws one patch on the lattice: the ring of petals lies along the bridge as a long
    //   ellipse, and as the wheel turns the patches go up one side of the bridge and come back down the other (which side: the
    //   way the wheel turns, from the seed), WheelTurn once round.
    //   LightFrame: s along the bridge from its start, d to its right, metres. The window's own plan: u north, v up from its
    //   middle; a petal's angle is from up towards north.
    public static partial class RoyalChapelRules
    {
        // ------------------------------------------------------------------ the bridge

        // From the west gallery's edge north-east to the east gallery, PaneCols x PaneRows panes of PaneSize, their tops
        // PaneUnder below the galleries' floor (where a gallery's floor lies over a pane's corner it wins).
        public const double LightX0 = GalleryX1, LightZ0 = 58.7, LightYaw = 45, PaneSize = 2, LightLong = PaneSize * PaneCols, LightHalf = PaneSize * PaneRows / 2,
                            PaneThick = .12, PaneUnder = .02;
        public const int PaneCols = 18, PaneRows = 6, PaneCount = PaneCols * PaneRows;
        public static readonly Turned LightFrame = new Turned(LightX0, LightZ0, LightYaw);
        // Under the bridge, high over the nave: whoever falls through it goes back at once (d from LightKillLeft to
        // LightKillRight, wider than the lattice: a body thrown off its side too; the chute's pawns pass well below it).
        public const double LightKillY0 = 3.4, LightKillY1 = 5.6, LightKillLeft = -6.9, LightKillRight = 8.5;
        public static double PaneS(int col) => (col + .5) * PaneSize;
        public static double PaneD(int row) => (row + .5) * PaneSize - LightHalf;

        // The pane s along, d to the right, or -1 (off the lattice): PaneRows * column + row.
        public static int PaneAt(double s, double d)
        {
            if (s < 0 || s >= LightLong || d <= -LightHalf || d >= LightHalf) return -1;
            return PaneRows * Math.Min(PaneCols - 1, (int)Math.Floor(s / PaneSize)) + Math.Min(PaneRows - 1, (int)Math.Floor((d + LightHalf) / PaneSize));
        }

        // ------------------------------------------------------------------ the window and its light

        // On the nave's east wall (WindowX), its middle on the bridge's own line beyond its end (WindowZ), WindowUp over the
        // galleries' floor: the small rose EyeR round, the ring of Petals petals from PetalIn to PetalOut. The ring's top falls
        // SunTop along the bridge and its foot SunFoot: that gives the sun's slope.
        public const int Petals = 12;
        public const double WindowX = NaveX1, EyeR = 1.7, PetalIn = 3.7, PetalOut = 8.2, PetalMid = (PetalIn + PetalOut) / 2, SunTop = 2, SunFoot = 35,
                            SunSlope = 2 * PetalMid / (SunFoot - SunTop), WheelTurn = 32, CrackSeconds = .6;
        public static double WindowReach => (WindowX - LightX0) * Math.Sqrt(2);
        public static double WindowUp => SunSlope * (WindowReach - (SunTop + SunFoot) / 2);
        public static double WindowY => GalleryY + WindowUp;
        public static double WindowZ => LightZ0 + (WindowX - LightX0);

        // Where the light through a point of the window falls on the bridge, and which point of the window shines on a point
        // of the bridge.
        public static void WindowToBridge(double u, double v, out double s, out double d)
        {
            d = -u / Math.Sqrt(2);
            s = WindowReach - d - (v + WindowUp) / SunSlope;
        }

        public static void BridgeToWindow(double s, double d, out double u, out double v)
        {
            u = -Math.Sqrt(2) * d;
            v = SunSlope * (WindowReach - s - d) - WindowUp;
        }

        // What a pane gets of the window: nothing ever, the turning ring, or the open middle.
        public enum PaneKind { Dark, Ring, Eye }

        static readonly double[] paneAngle = new double[PaneCount];   // where on the ring its light comes from
        static readonly PaneKind[] paneKind = Kinds();

        static PaneKind[] Kinds()
        {
            var kinds = new PaneKind[PaneCount];
            for (int i = 0; i < PaneCount; i++)
            {
                BridgeToWindow(PaneS(i / PaneRows), PaneD(i % PaneRows), out double u, out double v);
                double r = Math.Sqrt(u * u + v * v);
                paneAngle[i] = Math.Atan2(u, v) * Rad;
                kinds[i] = r <= EyeR ? PaneKind.Eye : r >= PetalIn && r <= PetalOut ? PaneKind.Ring : PaneKind.Dark;
            }
            return kinds;
        }

        public static PaneKind KindOf(int pane) => paneKind[pane];

        // ------------------------------------------------------------------ the shutters

        // The wheel's patterns, petal by petal (1: open): two pairs across from each other, a pair and two single petals, two
        // pairs and a single one, three and two. Four or five of the twelve let the sun through, so some two fifths of the
        // ring's panes hold at a time: with six to eight open (as first built) two thirds of them did, and even the bots that
        // never looked up ran over without a fall. Every pattern of three to five petals was tried for how long a runner who
        // reads the window needs (20 s, waiting included) and how often someone who only watches the floor falls (about once);
        // single petals alone leave strips so thin that he falls over and over. Which one, the way it turns (+1: from up
        // towards north) and where it starts come from the seed.
        static readonly string[] Shutters = { "110000110000", "110001000100", "110011000100", "111000110000" };
        const int ShutterSalt = 0x5C7;
        public static int PatternCount => Shutters.Length;
        public static int ShutterPattern(int seed) => (int)(Mix(seed, ShutterSalt, 0) % (uint)Shutters.Length);
        public static int ShutterWay(int seed) => (Mix(seed, ShutterSalt, 1) & 1) == 0 ? 1 : -1;
        public static bool PetalOpen(int pattern, int petal) => Shutters[pattern][(petal % Petals + Petals) % Petals] == '1';

        // The wheel's own time, 0 .. WheelTurn, and how far it has turned (degrees, from up towards north).
        public static double WheelTime(double t, int seed) => Wrap(t + Share(seed, ShutterSalt, 2) * WheelTurn, WheelTurn);
        public static double WheelAngle(double t, int seed) => ShutterWay(seed) * 360 * WheelTime(t, seed) / WheelTurn;

        // Which petal of the wheel stands at an angle of the window when the wheel's time is w.
        public static int PetalAt(double angle, double w, int way) => (int)Wrap(Math.Floor((way * angle - 360 * w / WheelTurn) / (360.0 / Petals) + .5), Petals);

        // Whether light falls on a pane at the wheel's time w, and whether it holds then: lit, or dark for less than
        // CrackSeconds.
        public static bool PaneLitAt(double w, int pattern, int way, int pane)
        {
            var kind = paneKind[pane];
            return kind == PaneKind.Eye || kind == PaneKind.Ring && PetalOpen(pattern, PetalAt(paneAngle[pane], w, way));
        }

        public static bool PaneHoldsAt(double w, int pattern, int way, int pane) => PaneLitAt(w, pattern, way, pane) || PaneLitAt(w - CrackSeconds, pattern, way, pane);

        public static bool PaneLit(double t, int seed, int pane) => PaneLitAt(WheelTime(t, seed), ShutterPattern(seed), ShutterWay(seed), pane);
        public static bool PaneHolds(double t, int seed, int pane) => PaneHoldsAt(WheelTime(t, seed), ShutterPattern(seed), ShutterWay(seed), pane);

        // A pane's look: Go lit, Warn cracking, Off gone.
        public static Cue PaneCue(double t, int seed, int pane) => PaneLit(t, seed, pane) ? Cue.Go : PaneHolds(t, seed, pane) ? Cue.Warn : Cue.Off;

        // How fast a patch goes along the bridge half way (where it goes fastest), m/s.
        public static double PatchSpeed => 2 * Math.PI / WheelTurn * PetalMid / SunSlope;
    }
}

using System;

namespace ChessFight.Network
{
    // ③ The votive candles (R1186 v5, 12-24): the wax chute as a pinball table. The user on v4: whoever dives down the chute is
    // through it in a moment, so the wax drips over it might as well not have been there ("있으나 없으나 필요가 없거든"), but the
    // sliding must stay free; of what was proposed (3.14) they chose this ("권장안으로 지어"). The chute is the great stand people
    // set their votive candles on: sockets in rows across it, and in most of them a candle in a glass as tall as a pawn.
    //   a glass    throws whoever touches it off to the side it was touched on and on down the chute (VotiveSide, ThrowDown), no
    //              knockdown. No way straight down passes between them all: one picks a glass's left or its right, again and again.
    //   an empty   socket is open down to its dark foot: whoever drops in begins again at the top of the chute (the porch's
    //              checkpoint). Which VotiveGone stand empty is the round's (VotivePatterns, by the seed).
    // Nothing is sent: which sockets are empty comes from the seed, and the PC that simulates the characters throws them; every
    // other PC sees a glass's flame leap up as a pawn comes to it.
    // Places are the chute's own, on its slope: VotiveU metres to the right of its middle line, VotiveW metres down along it from
    // its mouth.
    public static partial class RoyalChapelRules
    {
        // Rows of three and of two by turns, a row every 3.5 m, the two between the three: each glass stands before a gap of the
        // row above it.
        public const int VotiveCount = 15, VotiveRows = 6, VotiveGone = 2;
        public static readonly int[] VotiveRow = { 0, 0, 0, 1, 1, 2, 2, 2, 3, 3, 4, 4, 4, 5, 5 };
        public static readonly double[] VotiveU = { -4, 0, 4, -2, 2, -4, 0, 4, -2, 2, -4, 0, 4, -2, 2 },
                                        VotiveW = { 4, 4, 4, 7.5, 7.5, 11, 11, 11, 14.5, 14.5, 18, 18, 18, 21.5, 21.5 };
        // A glass, higher than a jump rises, on the gilded dish that fills its socket, level with the wax. What is left of the
        // socket without them: SocketRadius wide either side, SocketDeep down to its foot (its kill volume from SocketKill under the
        // wax). It takes such a hole to catch a pawn that dives: over one as wide as a glass (.85) five out of six went on (bots,
        // 12-24).
        public const double VotiveRadius = .9, VotiveTall = 1.25, SocketRadius = 1.15, SocketDeep = 1.6, SocketKill = .6;

        // The chute's length along its slope.
        public static double ChuteLong => Math.Sqrt(ChuteRun * ChuteRun + (LoftY - NaveY) * (LoftY - NaveY));

        // ------------------------------------------------------------------ the throw

        // Whoever comes within ThrowReach of a glass, or of the lower half of its flame (ThrowOver over its rim: nobody stands on a
        // glass, or hops from one to the next), is thrown: ThrowSide m/s across, ThrowDown on down the slope (what it had
        // is mostly lost: ThrowKeep of it at the most counts), ThrowUp off it; not again for ThrowAgain seconds.
        public const double ThrowReach = .12, ThrowOver = .35, ThrowSide = 4.2, ThrowOn = 2.4, ThrowKeep = .35, ThrowUp = 1.6, ThrowAgain = .2;

        // Which way glass i throws a body touched `across` metres to the right of its middle, -1 or 1: the way it was touched on,
        // but never where there is no way through between it and the wall.
        public static int VotiveSide(int i, double across)
        {
            int side = across < 0 ? -1 : 1;
            return Math.Abs(VotiveU[i] + side * (VotiveRadius + BodyHalf)) > ChuteHalf - BodyHalf ? -side : side;
        }

        public static double ThrowDown(double down) => Math.Max(ThrowOn, ThrowKeep * down);

        // ------------------------------------------------------------------ which sockets stand empty

        // Two, each in a row of its own; never in the first row, where one has just come over the edge, nor in the last, where the
        // stand is lower than a socket is deep, nor at the walls, where there would be no way round. Each pattern stands beside
        // its mirror image. (Three caught 42 of 100 bots that dived without looking and 34 of those that chose: too much luck.)
        static readonly int[][] VotivePatterns =
        {
            new[] { 3, 9 }, new[] { 4, 8 },
            new[] { 6, 8 }, new[] { 6, 9 },
            new[] { 3, 11 }, new[] { 4, 11 },
            new[] { 3, 8 }, new[] { 4, 9 },
        };
        const int VotiveSalt = 0x5C1;

        public static int VotivePatternCount => VotivePatterns.Length;
        public static int VotivePattern(int seed) => (int)(Mix(seed, VotiveSalt, 0) % (uint)VotivePatterns.Length);

        public static bool VotiveEmpty(int seed, int i) => Array.IndexOf(VotivePatterns[VotivePattern(seed)], i) >= 0;

        // Whether a round can leave socket i empty: only there the chute is open under its glass.
        public static bool VotiveOpens(int i)
        {
            foreach (var pattern in VotivePatterns)
                if (Array.IndexOf(pattern, i) >= 0) return true;
            return false;
        }

        // ------------------------------------------------------------------ the ways down

        public const int MeetsNothing = 0, MeetsGlass = 1, MeetsSocket = 2, MeetsWall = 3;

        // How far a body slides from (u, w) at `angle` degrees off straight down (to the right +) before it meets a glass, an
        // empty socket or a wall, `far` at the most, and which: what a player, a bot and the tests look for.
        public static double VotiveClear(int seed, double u, double w, double angle, double far, out int meets)
        {
            double du = Sin(angle), dw = Cos(angle), best = far;
            meets = MeetsNothing;
            if (Math.Abs(du) > 1e-9)
            {
                double s = ((du < 0 ? -1 : 1) * (ChuteHalf - BodyHalf) - u) / du;
                if (s < best && w + dw * s < ChuteLong)
                {
                    best = Math.Max(0, s);
                    meets = MeetsWall;
                }
            }
            for (int i = 0; i < VotiveCount; i++)
            {
                bool gone = VotiveEmpty(seed, i);
                double r = gone ? SocketRadius + BodyHalf / 2 : VotiveRadius + BodyHalf, x = VotiveU[i] - u, y = VotiveW[i] - w;
                double along = x * du + y * dw, off = x * x + y * y - along * along;
                if (along <= 0 || off >= r * r) continue;
                double s = Math.Max(0, along - Math.Sqrt(r * r - off));
                if (s >= best) continue;
                best = s;
                meets = gone ? MeetsSocket : MeetsGlass;
            }
            return best;
        }
    }
}
